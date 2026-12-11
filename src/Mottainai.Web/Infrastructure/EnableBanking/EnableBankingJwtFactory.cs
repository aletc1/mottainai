using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>
/// Builds the RS256 JWT that authenticates every Enable Banking call: <c>kid</c> is the application id, the issuer is
/// <c>enablebanking.com</c> and the audience <c>api.enablebanking.com</c>. The API accepts at most 24 hours of lifetime;
/// one hour is used and the token is reused until it is about to expire.
/// </summary>
public sealed class EnableBankingJwtFactory(TimeProvider clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);
    private static readonly TimeSpan RenewBefore = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, CachedToken> _tokens = new();
    private readonly ConcurrentDictionary<string, RSA> _keys = new();

    public string Create(EnableBankingAppOptions app)
    {
        var now = clock.GetUtcNow();
        if (_tokens.TryGetValue(app.Name, out var cached) && cached.Expires - now > RenewBefore)
        {
            return cached.Token;
        }

        var rsa = _keys.GetOrAdd(app.Name, _ => LoadKey(app.PrivateKeyPath));
        var expires = now + Lifetime;
        var token = Sign(rsa, app.AppId, now, expires);
        _tokens[app.Name] = new CachedToken(token, expires);

        return token;
    }

    private static string Sign(RSA rsa, string appId, DateTimeOffset issuedAt, DateTimeOffset expires)
    {
        var header = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string>
        {
            ["typ"] = "JWT",
            ["alg"] = "RS256",
            ["kid"] = appId,
        });
        var claims = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["iss"] = "enablebanking.com",
            ["aud"] = "api.enablebanking.com",
            ["iat"] = issuedAt.ToUnixTimeSeconds(),
            ["exp"] = expires.ToUnixTimeSeconds(),
        });

        var signingInput = $"{WebEncoders.Base64UrlEncode(header)}.{WebEncoders.Base64UrlEncode(claims)}";
        var signature = rsa.SignData(Encoding.ASCII.GetBytes(signingInput), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        return $"{signingInput}.{WebEncoders.Base64UrlEncode(signature)}";
    }

    private static RSA LoadKey(string path)
    {
        var expanded = path.StartsWith("~/", StringComparison.Ordinal)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), path[2..])
            : path;

        var rsa = RSA.Create();
        rsa.ImportFromPem(File.ReadAllText(expanded));

        return rsa;
    }

    private sealed record CachedToken(string Token, DateTimeOffset Expires);
}

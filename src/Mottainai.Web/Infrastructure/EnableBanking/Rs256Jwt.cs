using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>The JWT Enable Banking expects: RS256, <c>kid</c> = application id, issuer <c>enablebanking.com</c>, audience <c>api.enablebanking.com</c>, at most 24 h of life.</summary>
public static class Rs256Jwt
{
    public static readonly TimeSpan MaxLifetime = TimeSpan.FromHours(24);

    /// <summary>The <c>header.claims</c> part that is signed. Throws if the lifetime is not positive or exceeds the 24 hours the API accepts.</summary>
    public static string SigningInput(string applicationId, DateTimeOffset issuedAt, DateTimeOffset expires)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationId);
        var lifetime = expires - issuedAt;
        if (lifetime <= TimeSpan.Zero || lifetime > MaxLifetime)
        {
            throw new ArgumentOutOfRangeException(nameof(expires), "A JWT must live more than zero and at most 24 hours.");
        }

        var header = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string>
        {
            ["typ"] = "JWT",
            ["alg"] = "RS256",
            ["kid"] = applicationId,
        });
        var claims = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["iss"] = "enablebanking.com",
            ["aud"] = "api.enablebanking.com",
            ["iat"] = issuedAt.ToUnixTimeSeconds(),
            ["exp"] = expires.ToUnixTimeSeconds(),
        });

        return $"{WebEncoders.Base64UrlEncode(header)}.{WebEncoders.Base64UrlEncode(claims)}";
    }

    public static byte[] SigningBytes(string signingInput) => Encoding.ASCII.GetBytes(signingInput);
}

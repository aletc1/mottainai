using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Infrastructure.EnableBanking.Signing;

namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>
/// Builds the JWT of a connector through an <see cref="IJwtSigner"/> and caches it in memory until shortly before it expires, so Key Vault is called once
/// an hour per connector and not once per request. Concurrent callers of one connector share a single signing.
/// </summary>
public sealed class EnableBankingJwtProvider(IJwtSigner signer, TimeProvider clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);
    private static readonly TimeSpan RenewBefore = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<(string, string), CachedToken> _tokens = new();
    private readonly ConcurrentDictionary<(string, string), SemaphoreSlim> _gates = new();

    public async ValueTask<string> GetTokenAsync(BankConnector connector, CancellationToken ct)
    {
        var key = (connector.ApplicationId, connector.KeyReference);
        if (TryGetFresh(key, out var token))
        {
            return token;
        }

        var gate = _gates.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            if (TryGetFresh(key, out token))
            {
                return token;
            }

            var issuedAt = clock.GetUtcNow();
            var expires = issuedAt + Lifetime;
            var signingInput = Rs256Jwt.SigningInput(connector.ApplicationId, issuedAt, expires);
            var digest = SHA256.HashData(Rs256Jwt.SigningBytes(signingInput));
            var signature = await signer.SignRs256Async(connector.KeyReference, digest, ct);

            token = $"{signingInput}.{WebEncoders.Base64UrlEncode(signature)}";
            _tokens[key] = new CachedToken(token, expires);

            return token;
        }
        finally
        {
            gate.Release();
        }
    }

    private bool TryGetFresh((string, string) key, out string token)
    {
        if (_tokens.TryGetValue(key, out var cached) && cached.Expires - clock.GetUtcNow() > RenewBefore)
        {
            token = cached.Token;

            return true;
        }

        token = "";

        return false;
    }

    private sealed record CachedToken(string Token, DateTimeOffset Expires);
}

namespace Mottainai.Web.Infrastructure.EnableBanking.Signing;

/// <summary>
/// Signs the SHA-256 digest of a JWT's signing input with a connector's RSA key (RS256, PKCS#1 v1.5). The private key never reaches this process in
/// Azure: <see cref="KeyVaultJwtSigner"/> sends the digest to Key Vault. Failures to reach or use the key throw
/// <see cref="Application.Banking.Errors.ConnectorMisconfiguredException"/> with the reason <c>KEY_UNAVAILABLE</c>.
/// </summary>
public interface IJwtSigner
{
    Task<byte[]> SignRs256Async(string keyReference, byte[] sha256Digest, CancellationToken ct);
}

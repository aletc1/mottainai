using System.Security.Cryptography;
using Mottainai.Web.Infrastructure.EnableBanking.Signing;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking.Signing;

/// <summary>Signs with a test RSA key and counts the calls, like Key Vault would be called.</summary>
internal sealed class RsaJwtSigner(RSA rsa) : IJwtSigner
{
    private int _calls;

    public int Calls => _calls;

    public string? LastKeyReference { get; private set; }

    public async Task<byte[]> SignRs256Async(string keyReference, byte[] sha256Digest, CancellationToken ct)
    {
        Interlocked.Increment(ref _calls);
        LastKeyReference = keyReference;
        await Task.Yield();

        return rsa.SignHash(sha256Digest, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    }
}

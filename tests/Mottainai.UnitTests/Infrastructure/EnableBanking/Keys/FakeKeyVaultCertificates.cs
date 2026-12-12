using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Azure;
using Azure.Security.KeyVault.Certificates;
using Mottainai.Web.Infrastructure.EnableBanking.Keys;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking.Keys;

/// <summary>A vault that remembers what it was asked and fails on demand. <c>Create</c> answers with a real self-signed certificate.</summary>
internal sealed class FakeKeyVaultCertificates : IKeyVaultCertificates
{
    public string? CreatedName { get; private set; }

    public string? ImportedName { get; private set; }

    public CertificatePolicy? Policy { get; private set; }

    /// <summary>The very array handed to the vault, so the test can check it is wiped afterwards.</summary>
    public byte[]? ImportedPkcs12 { get; private set; }

    /// <summary>What the vault saw in it before the service wiped it.</summary>
    public X509Certificate2? ImportedCertificate { get; private set; }

    public List<string> Deleted { get; } = [];

    public RequestFailedException? Failure { get; set; }

    public Task<byte[]> CreateAsync(string name, CertificatePolicy policy, CancellationToken ct)
    {
        FailIfAsked();
        CreatedName = name;
        Policy = policy;

        return Task.FromResult(SelfSigned());
    }

    public Task<byte[]> ImportAsync(string name, byte[] pkcs12, CertificatePolicy policy, CancellationToken ct)
    {
        FailIfAsked();
        ImportedName = name;
        Policy = policy;
        ImportedPkcs12 = pkcs12;
        ImportedCertificate = X509CertificateLoader.LoadPkcs12(pkcs12, null, X509KeyStorageFlags.Exportable);

        return Task.FromResult(ImportedCertificate.RawData);
    }

    public Task DeleteAsync(string name, CancellationToken ct)
    {
        FailIfAsked();
        Deleted.Add(name);

        return Task.CompletedTask;
    }

    private void FailIfAsked()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }

    private static byte[] SelfSigned()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddYears(1));

        return certificate.RawData;
    }
}

using Azure.Security.KeyVault.Certificates;

namespace Mottainai.Web.Infrastructure.EnableBanking.Keys;

public sealed class AzureKeyVaultCertificates(CertificateClient client) : IKeyVaultCertificates
{
    public async Task<byte[]> CreateAsync(string name, CertificatePolicy policy, CancellationToken ct)
    {
        var operation = await client.StartCreateCertificateAsync(name, policy, enabled: true, tags: null, ct);
        var certificate = await operation.WaitForCompletionAsync(ct);

        return certificate.Value.Cer;
    }

    public async Task<byte[]> ImportAsync(string name, byte[] pkcs12, CertificatePolicy policy, CancellationToken ct)
    {
        var certificate = await client.ImportCertificateAsync(new ImportCertificateOptions(name, pkcs12) { Policy = policy }, ct);

        return certificate.Value.Cer;
    }

    public async Task DeleteAsync(string name, CancellationToken ct) => await client.StartDeleteCertificateAsync(name, ct);
}

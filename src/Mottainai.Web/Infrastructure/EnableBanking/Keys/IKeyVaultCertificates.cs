using Azure.Security.KeyVault.Certificates;

namespace Mottainai.Web.Infrastructure.EnableBanking.Keys;

/// <summary>The three Key Vault certificate operations the key service needs, so its decisions (the policy above all) can be tested without a vault. Throws the SDK's exceptions.</summary>
public interface IKeyVaultCertificates
{
    /// <summary>Creates a certificate and its key inside the vault and returns the public certificate (DER).</summary>
    Task<byte[]> CreateAsync(string name, CertificatePolicy policy, CancellationToken ct);

    /// <summary>Imports a PKCS#12 and returns the public certificate (DER). With a non-exportable policy the key can never be read back.</summary>
    Task<byte[]> ImportAsync(string name, byte[] pkcs12, CertificatePolicy policy, CancellationToken ct);

    Task DeleteAsync(string name, CancellationToken ct);
}

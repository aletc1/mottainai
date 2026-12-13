using System.Security.Cryptography.X509Certificates;
using Azure.Identity;
using Azure.Security.KeyVault.Certificates;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// Loads the OpenIddict signing and encryption certificates from Key Vault at startup: every enabled, unexpired version, newest first, so a rotation adds a
/// version and the older ones keep validating tokens until they expire. Failing here is deliberate (like the IBAN key): the OpenIddict server runs on every
/// request, so a lazy failure would take sign-in and banking down with it.
/// </summary>
public static class OAuthCertificates
{
    public const string SigningName = "oauth-signing";

    public const string EncryptionName = "oauth-encryption";

    public static IReadOnlyList<X509Certificate2> Load(Uri vaultUri, string name, TimeProvider clock)
    {
        var client = new CertificateClient(vaultUri, new DefaultAzureCredential());
        var now = clock.GetUtcNow();

        var versions = client.GetPropertiesOfCertificateVersions(name)
            .Where(p => p.Enabled != false && (p.ExpiresOn is null || p.ExpiresOn > now))
            .OrderByDescending(p => p.CreatedOn)
            .ToList();
        if (versions.Count == 0)
        {
            throw new InvalidOperationException(
                $"Key Vault certificate '{name}' has no enabled, unexpired version. Run infra/keyvault/create-oauth-certificates.sh before deploying (docs/infra.md).");
        }

        return versions.Select(p => client.DownloadCertificate(name, p.Version).Value).ToList();
    }
}

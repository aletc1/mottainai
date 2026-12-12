using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Azure.Identity;
using Azure.Security.KeyVault.Certificates;
using Azure.Security.KeyVault.Keys.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Infrastructure.EnableBanking;
using Mottainai.Web.Infrastructure.EnableBanking.Keys;
using Mottainai.Web.Infrastructure.EnableBanking.Signing;

namespace Mottainai.IntegrationTests.EnableBanking.Live;

/// <summary>
/// Against a real Key Vault, with the identity of whoever runs it (<c>az login</c>). Skipped unless <c>MOTTAINAI_KV_TEST_URI</c> is set. The vault refuses data-plane
/// calls from outside its virtual network, so first add your address for a few minutes (<c>az keyvault network-rule add</c>, as in docs/infra.md section 6) and give
/// yourself <c>Key Vault Certificates Officer</c> and <c>Key Vault Crypto User</c> on it. It creates a certificate with a non-exportable key, signs a JWT with it
/// through <see cref="KeyVaultJwtSigner"/>, verifies the JWT with the public certificate that came back, and deletes the certificate.
/// </summary>
public class KeyVaultSigningLiveTests
{
    [Fact]
    public async Task KeyVault_CreatesANonExportableKey_SignsAJwt_AndDeletesIt()
    {
        var (service, signer) = Connect();
        var ct = TestContext.Current.CancellationToken;

        var key = await service.CreateKeyAsync(Guid.CreateVersion7(), ct);

        await SignVerifyAndDeleteAsync(service, signer, key, expectedPublicKey: null, ct);
    }

    /// <summary>Import is what lets a connector registered with a local key keep its certificate in Enable Banking.</summary>
    [Fact]
    public async Task KeyVault_ImportsAPemAsANonExportableKey_AndSignsWithIt()
    {
        var (service, signer) = Connect();
        var ct = TestContext.Current.CancellationToken;
        using var local = RSA.Create(2048);

        var key = await service.ImportPemAsync(Guid.CreateVersion7(), System.Text.Encoding.UTF8.GetBytes(local.ExportPkcs8PrivateKeyPem()), ct);

        await SignVerifyAndDeleteAsync(service, signer, key, expectedPublicKey: local.ExportSubjectPublicKeyInfo(), ct);
    }

    private static (KeyVaultConnectorKeyService Service, KeyVaultJwtSigner Signer) Connect()
    {
        var vault = Environment.GetEnvironmentVariable("MOTTAINAI_KV_TEST_URI");
        Assert.SkipUnless(!string.IsNullOrWhiteSpace(vault), "Set MOTTAINAI_KV_TEST_URI to the vault address to run it.");

        var credential = new DefaultAzureCredential();

        return (
            new KeyVaultConnectorKeyService(new AzureKeyVaultCertificates(new CertificateClient(new Uri(vault!), credential)), TimeProvider.System),
            new KeyVaultJwtSigner(name => new CryptographyClient(new Uri($"{vault!.TrimEnd('/')}/keys/{name}"), credential)));
    }

    private static async Task SignVerifyAndDeleteAsync(KeyVaultConnectorKeyService service, KeyVaultJwtSigner signer, ConnectorKey key, byte[]? expectedPublicKey, CancellationToken ct)
    {
        try
        {
            // Key Vault applies a new key to signing within moments, but not instantly.
            var token = "";
            for (var attempt = 0; attempt < 10; attempt++)
            {
                try
                {
                    token = await new EnableBankingJwtProvider(signer, TimeProvider.System).GetTokenAsync(new BankConnector("live-test", key.KeyName), ct);
                    break;
                }
                catch (Mottainai.Web.Application.Banking.Errors.ConnectorMisconfiguredException) when (attempt < 9)
                {
                    await Task.Delay(TimeSpan.FromSeconds(3), ct);
                }
            }

            var parts = token.Split('.');
            parts.Length.ShouldBe(3);
            using var certificate = X509Certificate2.CreateFromPem(key.PublicCertificatePem);
            using var publicKey = certificate.GetRSAPublicKey()!;
            publicKey
                .VerifyData(System.Text.Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), WebEncoders.Base64UrlDecode(parts[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
                .ShouldBeTrue("the signature made inside Key Vault verifies with the public certificate that was returned");
            if (expectedPublicKey is not null)
            {
                publicKey.ExportSubjectPublicKeyInfo().ShouldBe(expectedPublicKey, "the imported key is the one that was given");
            }
        }
        finally
        {
            await service.DeleteAsync(key.KeyName, ct);
        }
    }
}

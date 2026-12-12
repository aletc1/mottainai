using Azure.Extensions.AspNetCore.Configuration.Secrets;
using Azure.Security.KeyVault.Secrets;

namespace Mottainai.Web.Infrastructure.Security;

/// <summary>Loads only the IBAN key from Key Vault (secret <c>Iban--HmacKey</c> becomes <c>Iban:HmacKey</c>), so no other secret ends up in configuration by accident.</summary>
public sealed class IbanKeyVaultSecretManager : KeyVaultSecretManager
{
    public override bool Load(SecretProperties secret) => secret.Name.StartsWith("Iban--", StringComparison.Ordinal);
}

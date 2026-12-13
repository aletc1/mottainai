using Azure.Extensions.AspNetCore.Configuration.Secrets;
using Azure.Security.KeyVault.Secrets;

namespace Mottainai.Web.Infrastructure.Security;

/// <summary>
/// Loads only the secrets the application reads: <c>Iban--HmacKey</c> becomes <c>Iban:HmacKey</c>, and <c>Auth--...</c> becomes <c>Auth:...</c> (provider client
/// ids and secrets, the platform-admin e-mail). Anything else in the vault stays out of configuration by accident.
/// </summary>
public sealed class AppKeyVaultSecretManager : KeyVaultSecretManager
{
    public override bool Load(SecretProperties secret) =>
        secret.Name.StartsWith("Iban--", StringComparison.Ordinal) || secret.Name.StartsWith("Auth--", StringComparison.Ordinal) || secret.Name.StartsWith("Market--", StringComparison.Ordinal);
}

namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>
/// <c>EnableBanking:LocalKeys</c>: where <see cref="Keys.LocalConnectorKeyService"/> keeps connector keys when there is no Key Vault. Setting <see cref="Path"/> turns the service on outside
/// Development (the end-to-end tests); start-up refuses it together with <c>KeyVault:Uri</c>, so it cannot be used in Azure.
/// </summary>
public sealed class EnableBankingLocalKeysOptions
{
    public string? Path { get; set; }
}

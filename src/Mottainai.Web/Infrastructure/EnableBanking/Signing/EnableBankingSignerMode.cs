namespace Mottainai.Web.Infrastructure.EnableBanking.Signing;

/// <summary>Where the private keys of the connectors are used: in Key Vault (Azure) or from a local PEM file (development, sandbox).</summary>
public enum EnableBankingSignerMode
{
    KeyVault,
    Pem,
}

namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>Bound from the <c>EnableBanking</c> configuration section (user-secrets in development).</summary>
public sealed class EnableBankingOptions
{
    public const string SectionName = "EnableBanking";

    public List<EnableBankingAppOptions> Apps { get; set; } = [];

    /// <summary>Base delay of the exponential backoff between retries of a GET. Tests shorten it; production keeps the default.</summary>
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>Base address of the API. Only tests and a future regional endpoint change it; both the sandbox and production applications use the default.</summary>
    public string BaseUrl { get; set; } = EnableBankingServiceCollectionExtensions.BaseUrl;

    /// <summary>Where connector keys are used. Unset: Key Vault when <c>KeyVault:Uri</c> is configured, otherwise local PEM files.</summary>
    public Signing.EnableBankingSignerMode? Signer { get; set; }

    public EnableBankingLocalKeysOptions LocalKeys { get; set; } = new();

    public EnableBankingAppOptions? Find(string? name) =>
        Apps.Find(app => string.Equals(app.Name, name, StringComparison.Ordinal));
}

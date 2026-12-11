namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>Bound from the <c>EnableBanking</c> configuration section (user-secrets in development).</summary>
public sealed class EnableBankingOptions
{
    public const string SectionName = "EnableBanking";

    public List<EnableBankingAppOptions> Apps { get; set; } = [];

    public EnableBankingAppOptions? Find(string? name) =>
        Apps.Find(app => string.Equals(app.Name, name, StringComparison.Ordinal));
}

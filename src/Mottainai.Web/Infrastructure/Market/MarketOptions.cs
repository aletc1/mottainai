namespace Mottainai.Web.Infrastructure.Market;

public sealed class MarketOptions
{
    public const string SectionName = "Market";

    /// <summary>
    /// Yahoo Finance has no official API and its terms allow personal use only: while Mottainai is a private family app this stays on. Turn it off before
    /// opening the app to other families (the provider then answers <c>personal-use-disabled</c>).
    /// </summary>
    public bool AllowPersonalUseSources { get; set; } = true;

    /// <summary>Sent to the sources that ask to be identified (Wikimedia, SEC-style). Generic on purpose: never a person's name or e-mail.</summary>
    public string UserAgent { get; set; } = "Mottainai-market/1.0 (private family finance app)";

    public ApiKeyOptions Finnhub { get; set; } = new();

    public ApiKeyOptions Fmp { get; set; } = new();

    public ApiKeyOptions OpenFigi { get; set; } = new();

    public Dictionary<string, MarketSourceOptions> Sources { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The source's settings: what is configured, with the defaults underneath.</summary>
    public MarketSourceOptions Source(string source)
    {
        var defaults = MarketSourceDefaults.For(source);
        if (!Sources.TryGetValue(source, out var configured))
        {
            return defaults;
        }

        return new MarketSourceOptions
        {
            BaseUrl = configured.BaseUrl ?? defaults.BaseUrl,
            RequestsPerMinute = configured.RequestsPerMinute ?? defaults.RequestsPerMinute,
            UserAgent = configured.UserAgent ?? defaults.UserAgent,
            CookieUrl = configured.CookieUrl ?? defaults.CookieUrl,
            CsvUrl = configured.CsvUrl ?? defaults.CsvUrl,
            PageUrl = configured.PageUrl ?? defaults.PageUrl,
        };
    }
}

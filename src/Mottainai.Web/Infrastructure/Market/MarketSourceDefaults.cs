namespace Mottainai.Web.Infrastructure.Market;

/// <summary>Base addresses and a prudent pace for each source. Yahoo gets a browser-like agent, as every client of its unofficial endpoints does; the rest are asked to be identified.</summary>
public static class MarketSourceDefaults
{
    public static MarketSourceOptions For(string source) => source switch
    {
        MarketSources.Yahoo => new()
        {
            BaseUrl = "https://query1.finance.yahoo.com/",
            CookieUrl = "https://fc.yahoo.com/",
            RequestsPerMinute = 60,
            UserAgent = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36",
        },
        // A lane of its own on the same host: a slow one, because Yahoo throttles by address and the prices share it (INV-4 measured a 429 after a few dozen calls from a laptop).
        MarketSources.YahooFundamentals => new()
        {
            BaseUrl = "https://query1.finance.yahoo.com/",
            CookieUrl = "https://fc.yahoo.com/",
            RequestsPerMinute = 12,
            UserAgent = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36",
        },
        MarketSources.Finnhub => new() { BaseUrl = "https://finnhub.io/", RequestsPerMinute = 50 },
        MarketSources.Fmp => new() { BaseUrl = "https://financialmodelingprep.com/", RequestsPerMinute = 10 },
        MarketSources.Wikipedia => new() { RequestsPerMinute = 120, WikidataUrl = "https://www.wikidata.org/", ArticleUrl = "https://{language}.wikipedia.org/" },
        MarketSources.Ecb => new() { BaseUrl = "https://www.ecb.europa.eu/", RequestsPerMinute = 20 },
        MarketSources.OpenFigi => new() { BaseUrl = "https://api.openfigi.com/", RequestsPerMinute = 20 },
        // The SEC allows ten requests a second and asks for less: eight, with an identifying agent (Market:Sec:UserAgent). Two hosts, so the addresses are absolute.
        MarketSources.Sec => new() { RequestsPerMinute = 480 },
        // filings.xbrl.org: no key, no contact; two requests a second is what the measurement used without a complaint. A relative address, so the base can point at a fake.
        MarketSources.XbrlOrg => new() { BaseUrl = "https://filings.xbrl.org/", RequestsPerMinute = 120 },
        // Wikidata's query service asks for few and identified requests; one batch of a hundred ISINs every few seconds is plenty for a weekly run.
        MarketSources.WikidataQuery => new() { BaseUrl = "https://query.wikidata.org/", RequestsPerMinute = 12 },
        MarketSources.Gleif => new() { BaseUrl = "https://mapping.gleif.org/", RequestsPerMinute = 10 },
        MarketSources.Xetra => new() { RequestsPerMinute = 10, PageUrl = "https://www.xetra.com/xetra-en/instruments/instruments", UserAgent = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36" },
        MarketSources.Frankfurt => new() { RequestsPerMinute = 10, PageUrl = "https://www.cashmarket.deutsche-boerse.com/cash-en/trading/Tradable-Instruments-Xetra/boersefrankfurt", UserAgent = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36" },
        _ => throw new ArgumentOutOfRangeException(nameof(source)),
    };
}

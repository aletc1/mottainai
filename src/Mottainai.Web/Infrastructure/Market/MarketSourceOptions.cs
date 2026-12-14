namespace Mottainai.Web.Infrastructure.Market;

/// <summary>Per-source settings under <c>Market:Sources:{Name}</c>. Anything left unset takes the source's default (<see cref="MarketSourceDefaults"/>).</summary>
public sealed class MarketSourceOptions
{
    public string? BaseUrl { get; set; }

    public int? RequestsPerMinute { get; set; }

    public string? UserAgent { get; set; }

    /// <summary>Yahoo only: the page that hands out the session cookie the crumb needs.</summary>
    public string? CookieUrl { get; set; }

    /// <summary>Xetra and Frankfurt: the page that links the CSV.</summary>
    public string? PageUrl { get; set; }

    /// <summary>Xetra and Frankfurt: the address of the "All tradable instruments" CSV, which Deutsche Börse changes with each publication.</summary>
    public string? CsvUrl { get; set; }

    /// <summary>Wikipedia only: the Wikidata site that finds an entity by ISIN.</summary>
    public string? WikidataUrl { get; set; }

    /// <summary>Wikipedia only: the article site, with <c>{language}</c> where the language code goes.</summary>
    public string? ArticleUrl { get; set; }
}

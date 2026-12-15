namespace Mottainai.Web.Infrastructure.Market;

public static class MarketSources
{
    public const string Yahoo = "yahoo";
    public const string YahooFundamentals = "yahoo-fundamentals";
    public const string Finnhub = "finnhub";
    public const string Fmp = "fmp";
    public const string Wikipedia = "wikipedia";
    public const string Ecb = "ecb";
    public const string OpenFigi = "openfigi";
    public const string Xetra = "xetra";
    public const string Frankfurt = "frankfurt";
    public const string Gleif = "gleif";
    public const string Sec = "sec";
    public const string Esef = "esef";

    /// <summary>The lane of filings.xbrl.org, the register that serves the ESEF reports (the accounts it yields are source <see cref="Esef"/>).</summary>
    public const string XbrlOrg = "xbrl-org";

    /// <summary>Wikidata's query service (INV-5 part B): the industries of European companies by ISIN.</summary>
    public const string WikidataQuery = "wikidata-query";
}

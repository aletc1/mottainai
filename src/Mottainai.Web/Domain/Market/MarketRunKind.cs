namespace Mottainai.Web.Domain.Market;

/// <summary>What a market refresh run does.</summary>
public enum MarketRunKind
{
    Catalogue,
    EndOfDay,
    Crypto,
    Fx,
    Warmup,
    Fundamentals,
    Gleif,
    Funnel,
    Sec,
    Esef,
    Wikidata,
    Checks,
}

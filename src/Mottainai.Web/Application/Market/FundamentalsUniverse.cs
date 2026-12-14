using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market;

/// <summary>
/// The stocks whose fundamentals are kept up to date: active common stocks with a home symbol and a market cap at or above the threshold, in the regions the source is asked for. Not funds,
/// depositary receipts, preference lines or SPACs (Yahoo's industry "Shell Companies"). A cap that is unknown (no rate for its currency, never read) keeps a stock out: it cannot be tested
/// against the threshold. Banks and REITs stay in: the page shows their accounts, and the ranking leaves them out by its own funnel.
/// </summary>
public static class FundamentalsUniverse
{
    public const string ShellIndustry = "Shell Companies";

    public static bool Includes(FundamentalsCandidate c, decimal minMarketCapEur, IReadOnlyCollection<HomeRegion> regions) =>
        c.IsActive
        && c.AssetClass == AssetClass.Stock
        && !string.IsNullOrWhiteSpace(c.Symbol)
        && SecurityKinds.IsOrdinaryShare(c.SecurityType)
        && !string.Equals(c.SourceIndustry, ShellIndustry, StringComparison.OrdinalIgnoreCase)
        && (regions.Count == 0 || (c.Region is { } region && regions.Contains(region)))
        && c.MarketCapEur is { } cap && cap >= minMarketCapEur;
}

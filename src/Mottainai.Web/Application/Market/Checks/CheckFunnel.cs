namespace Mottainai.Web.Application.Market.Checks;

/// <summary>What the latest weekly run says about a stock (INV-6), read as stored: the stage it stopped at, its quality percentile and its valuation range. <c>ValuationYears</c> is the run's own horizon.</summary>
public sealed record CheckFunnel(
    Guid RunId,
    DateTimeOffset AsOf,
    int Stage,
    string? FailedRule,
    decimal? QualityPct,
    string? PeerLevel,
    Funnel.ValuationRange? Valuation,
    int ValuationYears);

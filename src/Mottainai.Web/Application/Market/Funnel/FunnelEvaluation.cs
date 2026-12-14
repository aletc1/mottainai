using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// The outcome for one stock in one run. <c>Stage</c> is the stage it stopped at, or 5 when it was scored; <c>Reason</c>, <c>FailedRule</c> and <c>FailedValue</c> say why it stopped (all null when scored).
/// The metrics are the ratios the rules used; the percentiles and the score exist only for a scored company, and <c>GlobalRank</c> is 1…N in score order.
/// </summary>
public sealed record FunnelEvaluation(
    Guid InstrumentId,
    string Key,
    HomeRegion? Region,
    string? Country,
    string? SectorKey,
    string? IndustryKey,
    ClassificationOrigin? ClassificationOrigin,
    int Stage,
    FunnelReason? Reason,
    string? FailedRule,
    string? FailedValue)
{
    public decimal? Quality { get; init; }

    public decimal? FcfYield { get; init; }

    public decimal? EvEbitda { get; init; }

    public decimal? NetDebtEbitda { get; init; }

    public decimal? ShareGrowth { get; init; }

    public decimal? Pe { get; init; }

    public decimal? QualityPct { get; init; }

    public decimal? FcfYieldPct { get; init; }

    public decimal? EvEbitdaPct { get; init; }

    public decimal? PricePct { get; init; }

    public decimal? Score { get; init; }

    public decimal? FcfCv { get; init; }

    public string? PeerLevel { get; init; }

    public int? GlobalRank { get; init; }

    public ValuationRange? Valuation { get; init; }

    public FunnelMetrics? Metrics { get; init; }

    public bool Scored => GlobalRank is not null;
}

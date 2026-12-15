using Mottainai.Web.Application.Market.Funnel;

namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>
/// Where a stock stands in the screen: the stage it stopped at (5 is scored) and why, the figures the rules used, its percentiles and rank, the valuation range, the inputs with their years (kept for the last runs
/// only), its standing in the lists and its path through the last runs.
/// </summary>
public sealed record InstrumentFunnelDto(
    FunnelRunInfoDto Run,
    FunnelRunDataDto Data,
    string Key,
    string Name,
    string? Region,
    string? Country,
    string? SectorKey,
    string? IndustryKey,
    string? ClassificationOrigin,
    int Stage,
    string? Reason,
    string? FailedRule,
    string? FailedValue,
    FunnelRatiosDto Ratios,
    int? GlobalRank,
    ValuationRange? Valuation,
    FunnelMetrics? Metrics,
    FocusStandingDto? Global,
    FocusStandingDto? InRegion,
    IReadOnlyList<FunnelStepDto> History);

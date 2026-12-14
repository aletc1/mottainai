namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>A company in a list. The score is the sum of its quality and price percentiles (0 to 100): a rank from fixed rules, not a judgement. The valuation position is where today's price sits against its valuation range.</summary>
public sealed record FocusItemDto(
    int Rank,
    int GlobalRank,
    string Key,
    string Name,
    string? Isin,
    string? Region,
    string? Country,
    string? SectorKey,
    string? IndustryKey,
    decimal Score,
    decimal QualityPct,
    decimal PricePct,
    string? ValuationPosition,
    decimal? ImpliedReturn,
    string? ValuationCurrency,
    FocusMovementDto? Movement,
    FocusStandingDto Global,
    FocusStandingDto? InRegion);

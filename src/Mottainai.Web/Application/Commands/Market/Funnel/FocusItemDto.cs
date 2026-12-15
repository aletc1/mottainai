namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>A company in a list. The score is the sum of its quality and price percentiles (0 to 100): a rank from fixed rules, not a judgement. The valuation position is where today's price sits against its valuation range. <c>Checks</c> are the counts of its warning checks (INV-7), null when none are stored. <c>Range</c> is the valuation range with today's price in the accounts' currency, <c>PriceAt</c> the date of that price (null once the run's inputs are past retention). <c>Analysis</c> is the family's own mark: the only family data in a list that is otherwise the same for everyone.</summary>
public sealed record FocusItemDto(
    int Rank,
    int GlobalRank,
    string Key,
    string Name,
    string? Isin,
    string? Ticker,
    string? LogoUrl,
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
    FocusRangeDto? Range,
    DateTimeOffset? PriceAt,
    FocusMovementDto? Movement,
    FocusStandingDto Global,
    FocusStandingDto? InRegion,
    Checks.CheckSummaryDto? Checks = null,
    Investment.AnalysisMarkDto? Analysis = null);

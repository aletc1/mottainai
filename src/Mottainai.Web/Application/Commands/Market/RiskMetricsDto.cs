namespace Mottainai.Web.Application.Commands.Market;

/// <summary>Fractions (0.147 is 14.7 %), in <c>Currency</c>: the page's display currency when it asked for one and the rates allow it (computed from the series converted day by day), otherwise the one the instrument is quoted in. A figure is null when the history is too short for it.</summary>
public sealed record RiskMetricsDto(
    DateOnly AsOfDate,
    decimal YearsOfHistory,
    decimal? AnnualisedReturn10Y,
    decimal? AnnualisedReturn5Y,
    decimal? Volatility,
    decimal? MaxDrawdown,
    int? BestYear,
    decimal? BestYearReturn,
    int? WorstYear,
    decimal? WorstYearReturn,
    decimal? TotalReturn,
    decimal? Worst12Months,
    decimal? ReturnRiskRatio,
    decimal? PositiveMonthsPct,
    string? Currency,
    DateTimeOffset ComputedAt,
    string? Source = null);

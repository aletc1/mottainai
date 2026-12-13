namespace Mottainai.Web.Application.Market;

/// <summary>
/// Risk and return of a daily series. Fractions, not percentages (0.147 is 14.7 %). <c>WindowYears</c> is what the figures cover: the whole history up to 10 years.
/// <c>AnnualisedReturn</c> and <c>TotalReturn</c> are over that window; <c>AnnualisedReturn5Y</c> is null with less than 5 years of history.
/// </summary>
public sealed record RiskMetrics(
    DateOnly AsOfDate,
    decimal YearsOfHistory,
    decimal WindowYears,
    decimal? AnnualisedReturn,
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
    decimal? PositiveMonthsPct);

namespace Mottainai.Web.Domain.Market;

/// <summary>The risk and return figures of an instrument on one basis, recomputed after each end-of-day refresh. Fractions (0.147 is 14.7 %).</summary>
public sealed class InstrumentRiskMetrics
{
    public Guid InstrumentId { get; set; }

    public ReturnBasis Basis { get; set; }

    public DateOnly AsOfDate { get; set; }

    public string? Currency { get; set; }

    public decimal YearsOfHistory { get; set; }

    public decimal? AnnualisedReturn10Y { get; set; }

    public decimal? AnnualisedReturn5Y { get; set; }

    public decimal? Volatility { get; set; }

    public decimal? MaxDrawdown { get; set; }

    public int? BestYear { get; set; }

    public decimal? BestYearReturn { get; set; }

    public int? WorstYear { get; set; }

    public decimal? WorstYearReturn { get; set; }

    public decimal? TotalReturn { get; set; }

    public decimal? Worst12Months { get; set; }

    public decimal? ReturnRiskRatio { get; set; }

    public decimal? PositiveMonthsPct { get; set; }

    public DateTimeOffset ComputedAt { get; set; }
}

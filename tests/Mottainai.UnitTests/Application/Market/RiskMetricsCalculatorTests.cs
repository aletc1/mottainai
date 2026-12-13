using Mottainai.Web.Application.Market;

namespace Mottainai.UnitTests.Application.Market;

/// <summary>Hand-computed series: every expectation below is worked out on paper, not by the code under test.</summary>
public class RiskMetricsCalculatorTests
{
    private static List<PricePoint> Series(params (string Date, decimal Value)[] points) =>
        [.. points.Select(p => new PricePoint(DateOnly.Parse(p.Date, System.Globalization.CultureInfo.InvariantCulture), p.Value))];

    /// <summary>One point per month-end from 31 December 2019, values given in order.</summary>
    private static List<PricePoint> MonthEnds(params decimal[] values) =>
        [.. values.Select((v, i) => new PricePoint(new DateOnly(2019, 12, 1).AddMonths(i + 1).AddDays(-1), v))];

    [Fact]
    public void NotEnoughPoints_GivesNoMetrics() => RiskMetricsCalculator.Calculate(Series(("2026-01-02", 100m))).ShouldBeNull();

    [Fact]
    public void MaxDrawdown_IsTheWorstFallFromTheRunningPeak()
    {
        // peak 120, then 60: 60/120 - 1 = -50 %
        var metrics = RiskMetricsCalculator.Calculate(Series(("2026-01-02", 100m), ("2026-01-05", 120m), ("2026-01-06", 90m), ("2026-01-07", 110m), ("2026-01-08", 60m), ("2026-01-09", 100m)))!;

        metrics.MaxDrawdown.ShouldBe(-0.5m);
    }

    [Fact]
    public void TotalReturn_IsLastOverFirst()
    {
        var metrics = RiskMetricsCalculator.Calculate(Series(("2026-01-02", 100m), ("2026-01-09", 150m)))!;

        metrics.TotalReturn.ShouldBe(0.5m);
    }

    [Fact]
    public void Annualised_DoublingInTwoYearsIsAbout41Percent()
    {
        // 2020-12-31 to 2022-12-31 is 730 days = 1.998631 years: 2^(1/1.998631) - 1 = 0.414551 (calculator)
        var metrics = RiskMetricsCalculator.Calculate(Series(("2020-12-31", 100m), ("2021-12-31", 140m), ("2022-12-31", 200m)))!;

        ((double)metrics.AnnualisedReturn!.Value).ShouldBe(0.414551, 1e-4);
        metrics.AnnualisedReturn5Y.ShouldBeNull(); // less than 5 years of history
        ((double)metrics.YearsOfHistory).ShouldBe(1.9986, 1e-3);
    }

    [Fact]
    public void BestAndWorstYear_AreCompleteCalendarYears_AndTheCurrentYearIsExcluded()
    {
        // 2020: 100 -> 150 (+50 %), 2021: 150 -> 135 (-10 %), 2022: 135 -> 162 (+20 %); 2023 is partial (+ a lot) and must not count
        var metrics = RiskMetricsCalculator.Calculate(Series(("2019-12-31", 100m), ("2020-12-31", 150m), ("2021-12-31", 135m), ("2022-12-31", 162m), ("2023-06-30", 400m)))!;

        (metrics.BestYear, metrics.BestYearReturn).ShouldBe((2020, 0.5m));
        (metrics.WorstYear, metrics.WorstYearReturn).ShouldBe((2021, -0.1m));
    }

    [Fact]
    public void Volatility_OfAlternatingPlusMinusOnePercent_IsSampleStdevTimesRoot252()
    {
        // log returns +a, -a, +a, -a with a = ln(1.01) = 0.00995033; sample stdev = a * sqrt(4/3) = 0.0114896; times sqrt(252) = 15.8745 gives 0.182398
        var metrics = RiskMetricsCalculator.Calculate(Series(("2026-01-02", 100m), ("2026-01-05", 101m), ("2026-01-06", 100m), ("2026-01-07", 101m), ("2026-01-08", 100m)))!;

        ((double)metrics.Volatility!.Value).ShouldBe(0.182398, 1e-4);
    }

    [Fact]
    public void Worst12Months_AndPositiveMonths_UseMonthEnds()
    {
        // flat at 100 for months 0..12, then 70 at month 13: the worst 12 months is 70/100 - 1 = -30 %; no month rose, so 0 % positive
        var values = Enumerable.Repeat(100m, 13).Append(70m).ToArray();
        var metrics = RiskMetricsCalculator.Calculate(MonthEnds(values))!;

        metrics.Worst12Months.ShouldBe(-0.3m);
        metrics.PositiveMonthsPct.ShouldBe(0m);
    }

    [Fact]
    public void PositiveMonths_AreTheShareOfMonthsThatRose()
    {
        // months: 100 110 104.5 114.95 109.2025: rises, fall, rise, fall: 2 of 4
        var metrics = RiskMetricsCalculator.Calculate(MonthEnds(100m, 110m, 104.5m, 114.95m, 109.2025m))!;

        metrics.PositiveMonthsPct.ShouldBe(0.5m);
    }

    [Fact]
    public void Ratio_IsAnnualisedOverVolatility()
    {
        var metrics = RiskMetricsCalculator.Calculate(Series(("2020-12-31", 100m), ("2021-06-30", 90m), ("2021-12-31", 140m), ("2022-06-30", 150m), ("2022-12-31", 200m)))!;

        metrics.Volatility.ShouldNotBeNull();
        ((double)metrics.ReturnRiskRatio!.Value).ShouldBe((double)metrics.AnnualisedReturn! / (double)metrics.Volatility!, 1e-5);
    }

    [Fact]
    public void TheWindow_IsCappedAtTenYears_AndFiveYearFigureNeedsFiveYears()
    {
        // 12 years of year-end values doubling each time: the window covers the last 10 years only
        var points = Series(("2014-12-31", 1m), ("2016-12-31", 4m), ("2018-12-31", 16m), ("2020-12-31", 64m), ("2022-12-31", 256m), ("2024-12-31", 1024m), ("2026-12-31", 4096m));

        var metrics = RiskMetricsCalculator.Calculate(points)!;

        ((double)metrics.WindowYears).ShouldBe(10, 0.02);
        metrics.AnnualisedReturn5Y.ShouldNotBeNull();
        ((double)metrics.YearsOfHistory).ShouldBe(12, 0.02);
    }
}

using Mottainai.Web.Application.Market;

namespace Mottainai.UnitTests.Application.Market;

public class InvestmentSimulatorTests
{
    /// <summary>The first trading day of every month of 2026 (the 2nd), price 100 until June and 200 from July, plus a last value on 31 December.</summary>
    private static List<PricePoint> Year2026()
    {
        var points = Enumerable.Range(1, 12).Select(month => new PricePoint(new DateOnly(2026, month, 2), month <= 6 ? 100m : 200m)).ToList();
        points.Add(new PricePoint(new DateOnly(2026, 12, 31), 200m));

        return points;
    }

    [Fact]
    public void OneYear_ContributesTwelveMonths_AndValuesBothStrategiesByHand()
    {
        // contributed 1000 + 12 x 100 = 2200. Monthly: 10 units at 100 for the initial + 1 unit a month Jan-Jun (6) + 0.5 a month Jul-Dec (3) = 19 units x 200 = 3800.
        // Lump sum: 2200 / 100 = 22 units x 200 = 4400.
        var result = InvestmentSimulator.Simulate(Year2026(), initial: 1000m, monthly: 100m, years: 1)!;

        result.StartMonth.ShouldBe(new DateOnly(2026, 1, 1));
        result.Months.ShouldBe(12);
        result.Contributed.ShouldBe(2200m);
        result.TodayMonthly.ShouldBe(3800m);
        result.TodayLumpSum.ShouldBe(4400m);
        result.Truncated.ShouldBeFalse();
        result.Points[^1].Date.ShouldBe(new DateOnly(2026, 12, 31));
    }

    [Fact]
    public void FiveYearsBackFromDecember_StartInJanuary_AndContributeSixtyMonths()
    {
        // 60 monthly contributions from January 2022 to December 2026 inclusive: 1000 + 60 x 200 = 13000
        var points = new List<PricePoint>();
        for (var year = 2022; year <= 2026; year++)
        {
            for (var month = 1; month <= 12; month++)
            {
                points.Add(new PricePoint(new DateOnly(year, month, 3), 100m));
            }
        }

        var result = InvestmentSimulator.Simulate(points, initial: 1000m, monthly: 200m, years: 5)!;

        result.StartMonth.ShouldBe(new DateOnly(2022, 1, 1));
        result.Months.ShouldBe(60);
        result.Contributed.ShouldBe(13000m);
        result.TodayMonthly.ShouldBe(13000m); // flat prices: worth what was put in
    }

    [Fact]
    public void LessHistoryThanAsked_StartsLater_AndSaysSo()
    {
        var result = InvestmentSimulator.Simulate(Year2026(), initial: 0m, monthly: 100m, years: 5)!;

        result.Truncated.ShouldBeTrue();
        result.Months.ShouldBe(12);
        result.Contributed.ShouldBe(1200m);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1000, -1)]
    public void NothingToInvest_OrNegativeAmounts_GiveNoResult(double initial, double monthly) =>
        InvestmentSimulator.Simulate(Year2026(), (decimal)initial, (decimal)monthly, 1).ShouldBeNull();
}

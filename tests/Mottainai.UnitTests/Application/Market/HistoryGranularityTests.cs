using Mottainai.Web.Application.Market;

namespace Mottainai.UnitTests.Application.Market;

public class HistoryGranularityTests
{
    private static List<PricePoint> Days(DateOnly from, int count) => Enumerable.Range(0, count).Select(i => new PricePoint(from.AddDays(i), 100 + i)).ToList();

    [Theory]
    [InlineData("1M", "daily")]
    [InlineData("6M", "daily")]
    [InlineData("1Y", "weekly")]
    [InlineData("5Y", "monthly")]
    [InlineData("MAX", "monthly")]
    [InlineData("max", "monthly")]
    public void EachRange_HasItsGranularity(string range, string granularity) => HistoryGranularity.ForRange(range).ShouldBe(granularity);

    [Theory]
    [InlineData("1D")]
    [InlineData("2Y")]
    [InlineData("")]
    public void IntradayAndUnknownRanges_AreNotServed(string range) => HistoryGranularity.ForRange(range).ShouldBeNull();

    [Fact]
    public void Daily_KeepsEveryPoint()
    {
        var points = Days(new DateOnly(2026, 1, 1), 30);

        var (thinned, granularity) = HistoryGranularity.Thin(points, "1M");

        granularity.ShouldBe("daily");
        thinned.Count.ShouldBe(30);
    }

    [Fact]
    public void Weekly_KeepsTheLastBarOfEachIsoWeek()
    {
        // 2026-01-05 is a Monday. Three full weeks of Monday to Friday bars.
        var bars = Enumerable.Range(0, 21).Select(i => new DateOnly(2026, 1, 5).AddDays(i)).Where(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)).Select((d, i) => new PricePoint(d, i)).ToList();

        var (thinned, granularity) = HistoryGranularity.Thin(bars, "1Y");

        granularity.ShouldBe("weekly");
        thinned.Select(p => p.Date).ShouldBe([new DateOnly(2026, 1, 9), new DateOnly(2026, 1, 16), new DateOnly(2026, 1, 23)]);
    }

    [Fact]
    public void Weekly_GroupsByIsoWeek_SoTheNewYearWeekIsOneWeek()
    {
        // 2025-12-29 (Monday) to 2026-01-02 (Friday) is one ISO week that straddles the year.
        var bars = new[] { new DateOnly(2025, 12, 29), new DateOnly(2025, 12, 30), new DateOnly(2025, 12, 31), new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 2) }.Select((d, i) => new PricePoint(d, i)).ToList();

        var (thinned, _) = HistoryGranularity.Thin(bars, "1Y");

        thinned.Single().Date.ShouldBe(new DateOnly(2026, 1, 2));
    }

    [Fact]
    public void Monthly_KeepsTheLastBarOfEachMonth_InAscendingOrder_EvenIfTheInputIsNot()
    {
        var points = Days(new DateOnly(2026, 1, 1), 90).AsEnumerable().Reverse().ToList();

        var (thinned, granularity) = HistoryGranularity.Thin(points, "5Y");

        granularity.ShouldBe("monthly");
        thinned.Select(p => p.Date).ShouldBe([new DateOnly(2026, 1, 31), new DateOnly(2026, 2, 28), new DateOnly(2026, 3, 31)]);
    }

    [Fact]
    public void AVeryLongMaxHistory_FallsBackToQuarterly_ThenIsCapped()
    {
        // 40 years of month-end points is 480 months: over the cap, so quarterly (160).
        var months = Enumerable.Range(0, 480).Select(i => new PricePoint(new DateOnly(1986, 1, 15).AddMonths(i), i)).ToList();

        var (thinned, granularity) = HistoryGranularity.Thin(months, "MAX");

        granularity.ShouldBe("quarterly");
        thinned.Count.ShouldBe(160);
        thinned.Count.ShouldBeLessThanOrEqualTo(HistoryGranularity.MaxPoints);
    }

    [Fact]
    public void ADailySeriesLongerThanTheCap_KeepsEvenlySpacedPoints_AndTheLastOne()
    {
        var points = Days(new DateOnly(2020, 1, 1), 1_000);

        var (thinned, _) = HistoryGranularity.Thin(points, "6M");

        thinned.Count.ShouldBe(HistoryGranularity.MaxPoints);
        thinned[0].ShouldBe(points[0]);
        thinned[^1].ShouldBe(points[^1]);
    }

    [Fact]
    public void AnEmptySeries_StaysEmpty() => HistoryGranularity.Thin([], "1Y").Points.ShouldBeEmpty();
}

using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;

namespace Mottainai.UnitTests.Application.Market.Funnel;

public class YearEndClosesTests
{
    private static readonly YearEnd[] Years = [new(2024, new DateOnly(2024, 12, 31)), new(2025, new DateOnly(2025, 12, 31))];

    private static (DateOnly, decimal, string) Bar(int y, int m, int d, decimal close) => (new DateOnly(y, m, d), close, "EUR");

    [Fact]
    public void TheCloseIsTheLastBarAtOrBeforeTheYearEnd()
    {
        var closes = YearEndCloses.Pick(Years, [Bar(2024, 12, 27, 10m), Bar(2024, 12, 30, 11m), Bar(2025, 1, 2, 12m), Bar(2025, 12, 31, 20m)]);

        closes.Select(c => (c.FiscalYear, c.Close)).ShouldBe([(2024, 11m), (2025, 20m)]);
    }

    [Fact]
    public void ABarMoreThanTenDaysBeforeTheYearEnd_IsNotTheYearsClose()
    {
        YearEndCloses.Pick(Years, [Bar(2024, 12, 20, 10m)]).ShouldBeEmpty(); // eleven days
        YearEndCloses.Pick(Years, [Bar(2024, 12, 21, 10m)]).Select(c => c.FiscalYear).ShouldBe([2024]); // ten days, and too old for 2025
    }

    [Fact]
    public void WithoutBars_ThereAreNoCloses() => YearEndCloses.Pick(Years, []).ShouldBeEmpty();
}

public class FunnelSummaryTests
{
    [Fact]
    public void TheCountsAreGroupedByStageAndRegion_AndTheDroppedByRule()
    {
        FunnelEvaluation E(string key, HomeRegion? region, int stage, FunnelReason? reason = null, string? rule = null) =>
            new(Guid.CreateVersion7(), key, region, null, null, null, null, stage, reason, rule, null);

        var counts = FunnelSummary.Counts(
        [
            E("a", HomeRegion.US, 5),
            E("b", HomeRegion.US, 0, FunnelReason.Data, "no-price"),
            E("c", HomeRegion.Europe, 0, FunnelReason.Data, "no-price"),
            E("d", HomeRegion.Europe, 2, FunnelReason.Filter, "dilution"),
            E("e", null, 0, FunnelReason.Data, "no-price"),
        ]);

        counts.Stages["0"].ShouldBe(new SortedDictionary<string, int> { ["Europe"] = 1, ["None"] = 1, ["US"] = 1 });
        counts.Stages["5"]["US"].ShouldBe(1);
        counts.Dropped["Data:no-price"].Values.Sum().ShouldBe(3);
        counts.Dropped["Filter:dilution"]["Europe"].ShouldBe(1);
    }
}

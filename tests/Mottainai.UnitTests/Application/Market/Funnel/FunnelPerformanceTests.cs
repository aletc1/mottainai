using System.Diagnostics;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;
using static Mottainai.UnitTests.Application.Market.Funnel.FunnelData;

namespace Mottainai.UnitTests.Application.Market.Funnel;

public class FunnelPerformanceTests
{
    /// <summary>The size of the real universe (INV-4's census: about 14,600 stocks, and the funnel reads the ranked regions of them).</summary>
    private const int Universe = 15_000;

    [Fact]
    public void TheEngine_ScreensAndRanksARealSizeUniverseInSeconds()
    {
        var companies = Enumerable.Range(0, Universe).Select(i => Company($"co-{i:00000}", i % 2 == 0 ? "industrials" : i % 3 == 0 ? "technology" : "health", years: Years(4, y =>
        {
            y.SetFigure(FundamentalFigures.OperatingIncome, 50m + i * 7m % 90m);
            y.SetFigure(FundamentalFigures.FreeCashFlow, 70m + i % 23);
        })) with { MarketCapEur = 1_000_000_000m + i * 100_000m, MarketCap = 1_000_000_000m + i * 100_000m, IssuerLei = i % 50 == 0 ? "LEI" + i / 100 : null }).ToList();

        var watch = Stopwatch.StartNew();
        var screen = FunnelEngine.Screen(companies, Parameters, AsOf);
        var result = FunnelEngine.Complete(screen, new Dictionary<Guid, IReadOnlyList<FunnelYearEndClose>>(), Parameters, NoRates);
        watch.Stop();

        result.Count.ShouldBe(Universe);
        result.Count(e => e.Scored).ShouldBeGreaterThan(Universe / 2);
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(30), $"took {watch.Elapsed}");
    }

    [Fact]
    public void TheLists_AndTheirMovements_AreBuiltForARealSizeUniverseInMilliseconds()
    {
        var companies = Enumerable.Range(1, Universe).Select(i => new FocusCompany(Guid.CreateVersion7(), $"co-{i:00000}", i % 2 == 0 ? HomeRegion.US : HomeRegion.Europe, i % 11 == 0 ? "health" : "technology", null, i, 5, null, null)).ToList();
        var p = new FunnelParameters();

        var watch = Stopwatch.StartNew();
        var list = FocusLists.Build(companies, FocusScope.ForGlobal, p);
        var moves = FocusMovements.Compare(list, FocusLists.Build(companies.Skip(3).ToList(), FocusScope.ForGlobal, p), companies.ToDictionary(c => c.InstrumentId), false, p);
        watch.Stop();

        list.Items.Count.ShouldBeLessThanOrEqualTo(p.FocusSize);
        moves.ShouldNotBeNull();
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(5));
    }
}

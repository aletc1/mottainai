using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Market;
using Mottainai.Web.Application.Commands.Market.Funnel;
using static Mottainai.IntegrationTests.Market.FunnelHarness;

namespace Mottainai.IntegrationTests.Market;

/// <summary>The whole job (read, screen, publish) over a universe of the real size, with the time and the growth of the process measured. The figures (4.8 s and +148 MB for 15,000 companies on the development laptop) are in docs/funnel.md.</summary>
[Collection(SerialCollectionDefinition.Name)]
public class FunnelPerformanceTests(PostgresFixture postgres)
{
    private const int Universe = 15_000;

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFullRunOverTheRealSizeUniverse_FinishesInMinutes_WithBoundedMemory()
    {
        var captured = new Captured();
        await using var harness = await CreateAsync(postgres, captured, o => o.Funnel = new Web.Application.Market.Funnel.FunnelParameters { Regions = SixRegions });
        await SeedAsync(harness, Universe, SixRegions);
        GC.Collect();
        var baseline = Process.GetCurrentProcess().WorkingSet64;
        long peak = baseline;
        using var stop = new CancellationTokenSource();
        var sampler = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested)
            {
                peak = Math.Max(peak, Process.GetCurrentProcess().WorkingSet64);
                await Task.Delay(50);
            }
        }, CancellationToken.None);

        var watch = Stopwatch.StartNew();
        await RunAsync(harness);
        watch.Stop();
        await stop.CancelAsync();
        await sampler;

        await using var db = harness.NewContext();
        (await db.FunnelEvaluations.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(Universe);
        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromMinutes(3));
        (peak - baseline).ShouldBeLessThan(1024L * 1024 * 1024);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EveryViewOfThePage_AnswersInUnderASecond_OverTheRealSizeUniverse()
    {
        var captured = new Captured();
        await using var harness = await CreateAsync(postgres, captured, o => o.Funnel = new Web.Application.Market.Funnel.FunnelParameters { Regions = SixRegions });
        await SeedAsync(harness, Universe, SixRegions);
        await RunAsync(harness);
        using var system = harness.AsSystem();
        var ct = TestContext.Current.CancellationToken;
        var top = (await new GetFocusListHandler(harness.NewContext(), harness.Clock).Handle(new GetFocusList("global", null), ct)).Value!.Items[0].Key;

        // A cold call pays for the JIT and the first read; the page asks for each view once, so each is timed on its first call after one warm-up of the same code path.
        var views = new (string Name, Func<Task> Call)[]
        {
            ("focus global", () => new GetFocusListHandler(harness.NewContext(), harness.Clock).Handle(new GetFocusList("global", null), ct).AsTask()),
            ("focus region", () => new GetFocusListHandler(harness.NewContext(), harness.Clock).Handle(new GetFocusList("region:Europe", null), ct).AsTask()),
            ("focus sector", () => new GetFocusListHandler(harness.NewContext(), harness.Clock).Handle(new GetFocusList("sector:technology", null), ct).AsTask()),
            ("focus region and sector", () => new GetFocusListHandler(harness.NewContext(), harness.Clock).Handle(new GetFocusList("region:US,sector:health", null), ct).AsTask()),
            ("changes of a stored scope", () => new GetFocusChangesHandler(harness.NewContext()).Handle(new GetFocusChanges("region:Europe", null), ct).AsTask()),
            ("changes of a computed scope", () => new GetFocusChangesHandler(harness.NewContext()).Handle(new GetFocusChanges("sector:technology", null), ct).AsTask()),
            ("instrument funnel", () => new GetInstrumentFunnelHandler(harness.NewContext()).Handle(new GetInstrumentFunnel(top, null), ct).AsTask()),
            ("runs", () => new ListFunnelRunsHandler(harness.NewContext()).Handle(new ListFunnelRuns(), ct).AsTask()),
            ("search by region", () => new SearchInstrumentsHandler(harness.NewContext(), harness.Clock, harness.Cache).Handle(new SearchInstruments(null, null, false, 1, 24, Region: "Europe"), ct).AsTask()),
            ("search by sector", () => new SearchInstrumentsHandler(harness.NewContext(), harness.Clock, harness.Cache).Handle(new SearchInstruments(null, null, false, 1, 24, Sector: "technology"), ct).AsTask()),
            ("search by industry", () => new SearchInstrumentsHandler(harness.NewContext(), harness.Clock, harness.Cache).Handle(new SearchInstruments(null, null, false, 1, 24, Industry: "software"), ct).AsTask()),
            ("search in focus", () => new SearchInstrumentsHandler(harness.NewContext(), harness.Clock, harness.Cache).Handle(new SearchInstruments(null, null, false, 1, 24, InFocus: true), ct).AsTask()),
        };

        foreach (var (name, call) in views)
        {
            await call();
            var watch = Stopwatch.StartNew();
            await call();
            watch.Stop();
            watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(1), name);
        }
    }
}

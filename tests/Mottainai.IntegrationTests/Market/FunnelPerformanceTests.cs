using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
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
}

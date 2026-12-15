using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Domain.Market;
using static Mottainai.IntegrationTests.Market.FunnelHarness;

namespace Mottainai.IntegrationTests.Market;

/// <summary>The whole checks run (read, evaluate, write the first time and again unchanged) over a universe of the real size, with the time and the growth of the process measured. The figures are in docs/checks.md.</summary>
[Collection(SerialCollectionDefinition.Name)]
public class CheckPerformanceTests(PostgresFixture postgres)
{
    private const int Universe = 15_000;

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFullRunOverTheRealSizeUniverse_FinishesInMinutes_WithBoundedMemory()
    {
        var captured = new Captured();
        await using var harness = await CreateAsync(postgres, captured, o => o.Funnel = new Web.Application.Market.Funnel.FunnelParameters { Regions = SixRegions });
        await SeedAsync(harness, Universe, SixRegions);
        await RunAsync(harness);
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

        // The funnel run queued the checks; this is the first one (every row is new), the next one finds nothing to write.
        var first = Stopwatch.StartNew();
        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);
        first.Stop();
        await harness.Refresh.QueueAsync(MarketRunKind.Checks, "*", TestContext.Current.CancellationToken);
        var second = Stopwatch.StartNew();
        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);
        second.Stop();
        await stop.CancelAsync();
        await sampler;

        TestContext.Current.SendDiagnosticMessage($"checks over {Universe}: first run {first.Elapsed.TotalSeconds:0.0} s, unchanged run {second.Elapsed.TotalSeconds:0.0} s, working set +{(peak - baseline) / 1024 / 1024} MB");
        await using var db = harness.NewContext();
        (await db.CheckRuns.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(2);
        (await db.CheckRuns.AsNoTracking().OrderBy(r => r.AsOf).ThenBy(r => r.Id).Select(r => r.Evaluated).ToListAsync(TestContext.Current.CancellationToken)).ShouldBe([Universe, Universe]);
        first.Elapsed.ShouldBeLessThan(TimeSpan.FromMinutes(5));
        // The harness keeps every log line, including each EF command with its parameters (the batched inserts are megabytes), so the growth it sees is mostly that text: the bound is loose on purpose.
        (peak - baseline).ShouldBeLessThan(2L * 1024 * 1024 * 1024);
    }
}

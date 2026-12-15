using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// The warning checks of every stock of the universe, from stored data only (no source is called): after each weekly funnel run, nightly after the end-of-day windows, and on demand from /admin. The as-of instant is the run's window (a manual run: its creation),
/// never the clock. Stocks are read, evaluated and written in chunks, so the memory stays small however large the universe is; the run row is written once at the end, with the parameters, their version and the reference rate it used.
/// </summary>
public sealed class CheckJob(IServiceScopeFactory scopes, IOptions<MarketOptions> options, TimeProvider clock, ILogger<CheckJob> logger) : IMarketRefreshJob
{
    private const int ChunkSize = 250;

    public MarketRunKind Kind => MarketRunKind.Checks;

    public async Task<JobResult> RunAsync(MarketRefreshRun run, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        var started = clock.GetUtcNow();
        var p = options.Value.Checks;
        var asOf = run.WindowAt ?? run.CreatedAt;

        CheckContext context;
        List<Guid> universe;
        MarketCheckRun? previous;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            if (await db.CheckRuns.AsNoTracking().FirstOrDefaultAsync(r => r.RefreshRunId == run.Id, cancellationToken) is { } already)
            {
                return new JobResult(already.Evaluated, already.Evaluated, 0, 0);
            }

            previous = await db.CheckRuns.AsNoTracking().OrderByDescending(r => r.AsOf).ThenByDescending(r => r.Id).FirstOrDefaultAsync(cancellationToken);
            context = await CheckInputs.LoadContextAsync(db, asOf, cancellationToken);
            universe = await CheckInputs.LoadUniverseAsync(db, options.Value.Fundamentals.MinMarketCapEur, cancellationToken);
        }

        var checkRunId = Guid.CreateVersion7();
        var version = previous is null ? 1 : previous.ParamsVersion + (previous.ParamsHash != p.Hash() ? 1 : 0);
        var counts = new SortedDictionary<string, SortedDictionary<string, int>>(StringComparer.Ordinal);
        int evaluated = 0, changed = 0;
        foreach (var chunk in universe.Chunk(ChunkSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            var inputs = await CheckInputs.LoadInputsAsync(db, chunk, context, cancellationToken);
            var batch = new List<(Guid, IReadOnlyList<CheckResult>)>(inputs.Count);
            var screens = new List<(Guid, InitialScreenResult)>(inputs.Count);
            foreach (var input in inputs)
            {
                var results = CheckEngine.Evaluate(input, p, context.Fx, asOf);
                batch.Add((input.InstrumentId, results));
                screens.Add((input.InstrumentId, InitialScreen.Evaluate(input, results, p, context.Fx, asOf)));
                var perRegion = counts.TryGetValue(input.Region?.ToString() ?? "None", out var existing) ? existing : counts[input.Region?.ToString() ?? "None"] = new SortedDictionary<string, int>(StringComparer.Ordinal);
                foreach (var result in results)
                {
                    var name = result.Level.ToString();
                    perRegion[name] = perRegion.GetValueOrDefault(name) + 1;
                }
            }

            var (_, levelChanges) = await CheckStore.StoreAsync(db, batch, checkRunId, version, asOf, clock.GetUtcNow(), cancellationToken);
            await ScreenStore.StoreAsync(db, screens, version, asOf, clock.GetUtcNow(), cancellationToken);
            evaluated += inputs.Count;
            changed += levelChanges;
        }

        var row = new MarketCheckRun
        {
            Id = checkRunId,
            RefreshRunId = run.Id,
            FunnelRunId = context.FunnelRun?.Id,
            AsOf = asOf,
            ParamsHash = p.Hash(),
            ParamsVersion = version,
            Params = FunnelJson.Write(p),
            ReferenceRateId = context.Reference?.Id,
            ReferenceRate = context.Reference?.Rate,
            ReferenceLabel = context.Reference?.Label,
            ReferenceAsOf = context.Reference?.AsOf,
            Counts = FunnelJson.Write(counts),
            Evaluated = evaluated,
            Changed = changed,
            StartedAt = started,
            FinishedAt = clock.GetUtcNow(),
            DurationMs = (int)watch.ElapsedMilliseconds,
        };

        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            db.CheckRuns.Add(row);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                logger.ChecksPublished(row.Id, evaluated, changed, version, row.DurationMs);
            }
            catch (DbUpdateException ex) when (ex.IsUniqueViolation())
            {
                logger.ChecksRefused(run.Id.ToString("N"), "already-published");
            }
        }

        return new JobResult(universe.Count, evaluated, 0, universe.Count - evaluated);
    }
}

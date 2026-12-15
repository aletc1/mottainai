using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Weekly (Monday 06:00 Madrid) and on demand from /admin: runs the screen over the stored data of the ranked regions and publishes the result as an immutable snapshot with its movements against the previous run.
/// It reads the tables only and calls no source. The as-of instant is the run's window (or its creation for a manual run), never the clock, so the same stored data and parameters always give the same ranks.
/// </summary>
public sealed class FunnelJob(IServiceScopeFactory scopes, IOptions<MarketOptions> options, TimeProvider clock, ILogger<FunnelJob> logger, IMarketRefreshTrigger? trigger = null) : IMarketRefreshJob
{
    public MarketRunKind Kind => MarketRunKind.Funnel;

    public async Task<JobResult> RunAsync(MarketRefreshRun run, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        var started = clock.GetUtcNow();
        var p = options.Value.Funnel;
        var asOf = run.WindowAt ?? run.CreatedAt;

        IReadOnlyList<FunnelEvaluation> evaluations;
        MarketFunnelRun? previous;
        IReadOnlyList<FunnelCompany> companies;
        List<FocusCompany> previousCompanies;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            if (await db.FunnelRuns.AsNoTracking().FirstOrDefaultAsync(r => r.RefreshRunId == run.Id, cancellationToken) is { } already)
            {
                return new JobResult(already.Evaluated, already.Scored, 0, already.Evaluated - already.Scored);
            }

            // One consistent state for everything the run reads.
            await using var snapshot = await FunnelInputs.BeginSnapshotAsync(db, cancellationToken);
            previous = await db.FunnelRuns.AsNoTracking().OrderByDescending(r => r.AsOf).ThenByDescending(r => r.Id).FirstOrDefaultAsync(cancellationToken);
            var previousIds = previous is null ? [] : (await db.FunnelEvaluations.AsNoTracking().Where(e => e.RunId == previous.Id).Select(e => e.InstrumentId).ToListAsync(cancellationToken)).ToHashSet();
            companies = await FunnelInputs.LoadCompaniesAsync(db, p, previousIds, cancellationToken);
            var fx = await FunnelInputs.LoadFxAsync(db, asOf, cancellationToken);
            var screen = FunnelEngine.Screen(companies, p, asOf);
            var closes = await FunnelInputs.LoadClosesAsync(db, screen, cancellationToken);
            previousCompanies = previous is null ? [] : await LoadPreviousAsync(db, previous.Id, cancellationToken);
            await snapshot.CommitAsync(cancellationToken);

            evaluations = FunnelEngine.Complete(screen, closes, p, fx);
        }

        var parameters = FunnelJson.Read<FunnelParameters>(previous?.Params);
        var paramsChanged = previous is not null && previous.ParamsHash != p.Hash();
        var current = evaluations.Select(FunnelRows.ToFocusCompany).ToList();
        var movements = Movements(current, previousCompanies, previous is null ? null : parameters ?? p, p, paramsChanged);

        var finished = clock.GetUtcNow();
        var scored = evaluations.Count(e => e.Scored);
        var row = new MarketFunnelRun
        {
            RefreshRunId = run.Id,
            AsOf = asOf,
            PreviousRunId = previous?.Id,
            ParamsHash = p.Hash(),
            ParamsVersion = previous is null ? 1 : previous.ParamsVersion + (paramsChanged ? 1 : 0),
            Params = FunnelJson.Write(p.Materialised()),
            FundamentalsAsOf = FunnelJson.Write(FunnelSummary.AsOf(companies.Where(c => c.Years.Count > 0).Select(c => (c.Region, (DateTimeOffset?)c.Years.Max(y => y.FetchedAt))))),
            PricesAsOf = FunnelJson.Write(FunnelSummary.AsOf(companies.Select(c => (c.Region, c.PriceAt)))),
            Counts = FunnelJson.Write(FunnelSummary.Counts(evaluations)),
            Evaluated = evaluations.Count,
            Scored = scored,
            StartedAt = started,
            FinishedAt = finished,
            DurationMs = (int)watch.ElapsedMilliseconds,
        };

        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            if (!await FunnelPublisher.PublishAsync(db, row, evaluations, movements, cancellationToken))
            {
                logger.FunnelRefused(run.Id, "already-published");
            }
            else
            {
                await FunnelPublisher.TrimMetricsAsync(db, p.MetricsRetentionRuns, cancellationToken);
                logger.FunnelPublished(row.Id, evaluations.Count, scored, movements.Count, row.ParamsVersion, row.DurationMs);

                // INV-7: the checks read this run's valuations and percentiles, so they are queued once it is published (also for a manual run). A run already queued or running is enough.
                if (trigger is not null)
                {
                    try
                    {
                        await trigger.QueueAsync(MarketRunKind.Checks, "*", cancellationToken, MarketRunTrigger.Scheduled);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        // The snapshot is published; the nightly window will run the checks. A code, never the exception's text.
                        logger.FunnelRefused(run.Id, "checks-not-queued");
                    }
                }
            }
        }

        return new JobResult(evaluations.Count, scored, 0, evaluations.Count - scored);
    }

    private static async Task<List<FocusCompany>> LoadPreviousAsync(MottainaiDbContext db, Guid previousRunId, CancellationToken cancellationToken)
    {
        var rows = await (from e in db.FunnelEvaluations.AsNoTracking().Where(e => e.RunId == previousRunId)
                          join i in db.MarketInstruments.AsNoTracking() on e.InstrumentId equals i.Id
                          select new { Row = e, i.Key }).ToListAsync(cancellationToken);

        return [.. rows.Select(r => FunnelRows.ToFocusCompany(r.Row, r.Key))];
    }

    /// <summary>The stored movements: the global list and each ranked region's, this run against the previous one (built with the parameters that run had).</summary>
    private static List<(string Scope, FocusMovement Movement)> Movements(List<FocusCompany> current, List<FocusCompany> previous, FunnelParameters? previousParameters, FunnelParameters p, bool paramsChanged)
    {
        var scopes = new List<FocusScope> { FocusScope.ForGlobal };
        scopes.AddRange(p.RankedRegions.Order().Select(FocusScope.ForRegion));
        var byId = current.ToDictionary(c => c.InstrumentId);
        var result = new List<(string, FocusMovement)>();
        foreach (var scope in scopes)
        {
            var before = previousParameters is null ? null : FocusLists.Build(previous, scope, previousParameters);
            var after = FocusLists.Build(current, scope, p);
            result.AddRange(FocusMovements.Compare(before, after, byId, paramsChanged, p).Select(m => (scope.Text, m)));
        }

        return result;
    }
}

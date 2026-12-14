using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Writes a finished screen as one immutable snapshot, in one transaction: the run row, every evaluation (with its metrics when it got far enough to have any) and the stored movements. Chunks of rows are
/// saved and forgotten, so the memory stays bounded for the whole universe. The run's refresh-run id is unique, so a retry after a commit finds the snapshot already there instead of writing a second one.
/// </summary>
public static class FunnelPublisher
{
    private const int Chunk = 1000;

    /// <summary>Whether this call wrote the snapshot (false: it was already there).</summary>
    public static async Task<bool> PublishAsync(MottainaiDbContext db, MarketFunnelRun run, IReadOnlyList<FunnelEvaluation> evaluations, IReadOnlyList<(string Scope, FocusMovement Movement)> movements, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.FunnelRuns.Add(run);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return false;
        }

        foreach (var chunk in evaluations.Chunk(Chunk))
        {
            db.FunnelEvaluations.AddRange(chunk.Select(e => FunnelRows.ToRow(run.Id, e)));
            await db.SaveChangesAsync(cancellationToken);
            db.FunnelMetrics.AddRange(chunk.Select(e => FunnelRows.ToMetricsRow(run.Id, e)).OfType<MarketFunnelMetrics>());
            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();
        }

        foreach (var chunk in movements.Chunk(Chunk))
        {
            db.FocusChanges.AddRange(chunk.Select(m => FunnelRows.ToRow(run.Id, m.Scope, m.Movement)));
            await db.SaveChangesAsync(cancellationToken);
            db.ChangeTracker.Clear();
        }

        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    /// <summary>
    /// Drops the metrics of the runs older than the last <paramref name="keep"/> (the ranks, the reasons and the movements stay for every run). Tracked deletes of rows known only by their key: the bulk delete is
    /// banned. A run that something references (INV-9's analyses) will be added to the runs spared here.
    /// </summary>
    public static async Task<int> TrimMetricsAsync(MottainaiDbContext db, int keep, CancellationToken cancellationToken)
    {
        var old = await db.FunnelRuns.AsNoTracking().OrderByDescending(r => r.AsOf).ThenByDescending(r => r.Id).Skip(keep).Select(r => r.Id).ToListAsync(cancellationToken);
        var removed = 0;
        foreach (var runId in old)
        {
            while (true)
            {
                var keys = await db.FunnelMetrics.AsNoTracking().Where(m => m.RunId == runId).Select(m => m.InstrumentId).Take(2000).ToListAsync(cancellationToken);
                if (keys.Count == 0)
                {
                    break;
                }

                db.FunnelMetrics.RemoveRange(keys.Select(id => new MarketFunnelMetrics { RunId = runId, InstrumentId = id, Metrics = string.Empty }));
                await db.SaveChangesAsync(cancellationToken);
                db.ChangeTracker.Clear();
                removed += keys.Count;
            }
        }

        return removed;
    }
}

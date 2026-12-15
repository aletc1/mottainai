using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Writes the current checks of a batch of stocks and the history of their levels. A row is rewritten only when something it holds changed (the level, the reason or any figure, label or note), so a night that changes little writes little; a change of level also
/// appends one compact row to <c>instrument_check_changes</c> (the first computation has no previous level, a check that no longer applies ends as <c>None</c>). Tracked EF writes only: the bulk operations are banned.
/// </summary>
public static class CheckStore
{
    public const string RemovedLevel = "None";

    /// <returns>How many rows were written and how many levels changed.</returns>
    public static async Task<(int Written, int Changed)> StoreAsync(
        MottainaiDbContext db,
        IReadOnlyList<(Guid InstrumentId, IReadOnlyList<CheckResult> Results)> batch,
        Guid? runId,
        int paramsVersion,
        DateTimeOffset asOf,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var ids = batch.Select(b => b.InstrumentId).ToList();
        var existing = (await db.InstrumentChecks.Where(c => ids.Contains(c.InstrumentId)).ToListAsync(cancellationToken)).ToLookup(c => c.InstrumentId);
        int written = 0, changed = 0;
        foreach (var (instrumentId, results) in batch)
        {
            var have = existing[instrumentId].ToDictionary(c => c.CheckKey, StringComparer.Ordinal);
            foreach (var result in results)
            {
                var level = result.Level.ToString();
                if (!have.TryGetValue(result.Key, out var row))
                {
                    db.InstrumentChecks.Add(new MarketInstrumentCheck
                    {
                        InstrumentId = instrumentId,
                        CheckKey = result.Key,
                        Level = level,
                        Reason = result.Reason,
                        Detail = CheckDetail.Write(result),
                        ParamsVersion = paramsVersion,
                        RunId = runId,
                        AsOf = asOf,
                        ComputedAt = now,
                    });
                    db.CheckChanges.Add(Change(instrumentId, result.Key, now, runId, null, level, result));
                    written++;
                    changed++;
                    continue;
                }

                if (Same(CheckDetail.Read(row.CheckKey, row.Level, row.Reason, row.Detail), result))
                {
                    continue;
                }

                if (row.Level != level)
                {
                    db.CheckChanges.Add(Change(instrumentId, result.Key, now, runId, row.Level, level, result));
                    changed++;
                }

                row.Level = level;
                row.Reason = result.Reason;
                row.Detail = CheckDetail.Write(result);
                row.ParamsVersion = paramsVersion;
                row.RunId = runId;
                row.AsOf = asOf;
                row.ComputedAt = now;
                written++;
            }

            // A check that no longer applies (the origin line with nothing left to say) is removed, and its end is part of the history.
            var keys = results.Select(r => r.Key).ToHashSet(StringComparer.Ordinal);
            foreach (var stale in have.Values.Where(r => !keys.Contains(r.CheckKey)))
            {
                db.CheckChanges.Add(new MarketCheckChange { InstrumentId = instrumentId, CheckKey = stale.CheckKey, At = now, RunId = runId, FromLevel = stale.Level, ToLevel = RemovedLevel });
                db.InstrumentChecks.Remove(stale);
                written++;
                changed++;
            }
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is DbUpdateConcurrencyException || (ex is DbUpdateException update && update.IsUniqueViolation()))
        {
            // Another writer got to a stock first (an on-demand recompute beside the night's run, or two replicas): its rows are as current as these. The batch is one transaction, so
            // start again stock by stock and skip only the one that conflicts; a single stock that conflicts has been written by the other.
            db.ChangeTracker.Clear();
            if (batch.Count == 1)
            {
                return (0, 0);
            }

            int writtenAgain = 0, changedAgain = 0;
            foreach (var item in batch)
            {
                var (w, c) = await StoreAsync(db, [item], runId, paramsVersion, asOf, now, cancellationToken);
                writtenAgain += w;
                changedAgain += c;
            }

            return (writtenAgain, changedAgain);
        }

        return (written, changed);
    }

    private static MarketCheckChange Change(Guid instrumentId, string key, DateTimeOffset now, Guid? runId, string? from, string to, CheckResult result) =>
        new() { InstrumentId = instrumentId, CheckKey = key, At = now, RunId = runId, FromLevel = from, ToLevel = to, Value = CheckDetail.MainFigure(result) };

    private static bool Same(CheckResult stored, CheckResult next) =>
        stored.Level == next.Level
        && stored.Reason == next.Reason
        && stored.Figures.Count == next.Figures.Count && stored.Figures.All(f => next.Figures.TryGetValue(f.Key, out var v) && v == f.Value)
        && stored.Labels.Count == next.Labels.Count && stored.Labels.All(l => next.Labels.TryGetValue(l.Key, out var v) && v == l.Value)
        && stored.Notes.SequenceEqual(next.Notes);
}

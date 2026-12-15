using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Writes the initial screen of a batch of stocks (INV-7b), one row each. A row is rewritten only when a criterion changed (compared as values, not as text), so a night that changes little writes little. Tracked EF writes only: the bulk operations
/// are banned. A unique violation or a concurrency conflict means another writer stored the same stock first (an on-demand recompute beside the night's run, or two replicas): its row is as current as this one.
/// </summary>
public static class ScreenStore
{
    public static async Task<int> StoreAsync(MottainaiDbContext db, IReadOnlyList<(Guid InstrumentId, InitialScreenResult Screen)> batch, int paramsVersion, DateTimeOffset asOf, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var ids = batch.Select(b => b.InstrumentId).ToList();
        var existing = await db.InstrumentScreens.Where(s => ids.Contains(s.InstrumentId)).ToDictionaryAsync(s => s.InstrumentId, cancellationToken);
        var written = 0;
        foreach (var (instrumentId, screen) in batch)
        {
            if (!existing.TryGetValue(instrumentId, out var row))
            {
                db.InstrumentScreens.Add(new MarketInstrumentScreen
                {
                    InstrumentId = instrumentId,
                    Met = screen.Met,
                    NotMet = screen.NotMet,
                    NoData = screen.NoData,
                    NotApplicable = screen.NotApplicable,
                    Detail = ScreenDetail.Write(screen),
                    ParamsVersion = paramsVersion,
                    AsOf = asOf,
                    ComputedAt = now,
                });
                written++;
                continue;
            }

            if (ScreenDetail.Same(row.Detail, screen))
            {
                continue;
            }

            (row.Met, row.NotMet, row.NoData, row.NotApplicable) = (screen.Met, screen.NotMet, screen.NoData, screen.NotApplicable);
            (row.Detail, row.ParamsVersion, row.AsOf, row.ComputedAt) = (ScreenDetail.Write(screen), paramsVersion, asOf, now);
            written++;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is DbUpdateConcurrencyException || (ex is DbUpdateException update && update.IsUniqueViolation()))
        {
            db.ChangeTracker.Clear();
            if (batch.Count == 1)
            {
                return 0;
            }

            var again = 0;
            foreach (var item in batch)
            {
                again += await StoreAsync(db, [item], paramsVersion, asOf, now, cancellationToken);
            }

            return again;
        }

        return written;
    }
}

using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>Writes the in-memory health of the sources to <c>market_source_health</c> after each run, and raises the down and recovered events when a source crosses the threshold. Codes and counts only.</summary>
public sealed class MarketHealthStore(IServiceScopeFactory scopes, IMarketSourceHealth health, TimeProvider clock, ILogger<MarketHealthStore> logger)
{
    public const int DownAfterFailures = 3;

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        var snapshots = health.Snapshot();
        if (snapshots.Count == 0)
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var rows = await db.MarketSourceHealth.ToDictionaryAsync(r => r.Source, cancellationToken);
        foreach (var snapshot in snapshots)
        {
            if (!rows.TryGetValue(snapshot.Source, out var row))
            {
                row = new MarketSourceHealthRecord { Source = snapshot.Source };
                db.MarketSourceHealth.Add(row);
            }

            var wasDown = row.ConsecutiveFailures >= DownAfterFailures;
            (row.LastSuccessAt, row.LastFailureAt, row.LastErrorCode, row.ConsecutiveFailures, row.UpdatedAt) =
                (snapshot.LastSuccessAt, snapshot.LastFailureAt, snapshot.LastErrorCode, snapshot.ConsecutiveFailures, clock.GetUtcNow());

            if (!wasDown && snapshot.ConsecutiveFailures >= DownAfterFailures)
            {
                logger.SourceDown(snapshot.Source, snapshot.ConsecutiveFailures, snapshot.LastErrorCode);
            }
            else if (wasDown && snapshot.ConsecutiveFailures == 0)
            {
                logger.SourceRecovered(snapshot.Source);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}

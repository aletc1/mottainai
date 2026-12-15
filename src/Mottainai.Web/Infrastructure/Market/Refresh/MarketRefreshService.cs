using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Plans refresh windows: asks the planner which windows are due and queues one run for each. Two replicas that fire the same window insert the same (kind, scope, window) row: the loser of the
/// unique index stops, so a window is planned once. The scheduler only queues; the worker runs.
/// </summary>
public sealed class MarketRefreshService(IServiceScopeFactory scopes, MarketWindowPlanner planner, MarketRefreshSignal signal, TimeProvider clock) : IMarketRefreshTrigger
{
    /// <summary>Plans what is due now. Returns how many runs this replica queued.</summary>
    public async Task<int> TickAsync(CancellationToken cancellationToken) => await PlanAsync(clock.GetUtcNow(), cancellationToken);

    public async Task<int> PlanAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var queued = 0;
        foreach (var window in planner.Due(now))
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            if (await db.MarketRefreshRuns.AnyAsync(r => r.Kind == window.Kind && r.Scope == window.Scope && r.WindowAt == window.WindowAt, cancellationToken))
            {
                continue;
            }

            db.MarketRefreshRuns.Add(new MarketRefreshRun { Kind = window.Kind, Scope = window.Scope, WindowAt = window.WindowAt, Trigger = MarketRunTrigger.Scheduled, Status = MarketRunStatus.Queued, CreatedAt = now });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                queued++;
            }
            catch (DbUpdateException ex) when (ex.IsUniqueViolation())
            {
                // Another replica planned this window first.
            }
        }

        if (queued > 0)
        {
            signal.Wake();
        }

        return queued;
    }

    /// <summary>An administrator's "refresh now": one run, no window. <c>false</c> when a run of the same kind and scope is already queued or running.</summary>
    public async Task<bool> QueueAsync(MarketRunKind kind, string scope, CancellationToken cancellationToken, MarketRunTrigger trigger = MarketRunTrigger.Admin)
    {
        await using var services = scopes.CreateAsyncScope();
        var db = services.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        if (await db.MarketRefreshRuns.AnyAsync(r => r.Kind == kind && r.Scope == scope && (r.Status == MarketRunStatus.Queued || r.Status == MarketRunStatus.Running), cancellationToken))
        {
            return false;
        }

        db.MarketRefreshRuns.Add(new MarketRefreshRun { Kind = kind, Scope = scope, Trigger = trigger, Status = MarketRunStatus.Queued, CreatedAt = clock.GetUtcNow() });
        await db.SaveChangesAsync(cancellationToken);
        signal.Wake();

        return true;
    }
}

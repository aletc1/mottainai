using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application;
using Mottainai.Web.Application.Banking.Sync;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Infrastructure.Banking.Import;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Banking.Sync;

/// <summary>
/// The scheduled half of synchronisation: it only <b>enqueues</b>. At each window it adds one <c>Scheduled</c> run to <c>sync_runs</c> per usable connection of every family, and the import worker
/// of S6 runs them (docs/decisions/0007-import-execution-model.md). Two replicas can both tick: the window row is unique and so is a run per connection and window, so only one of them plans it
/// (docs/decisions/0009-sync-concurrency-control.md). Listing the connections of every family is the one use of the system scope; each connection is then handled in its own tenant scope, with
/// its own <c>DbContext</c>, so one failing connection never stops the others. A window row holds counts only. Nothing financial is logged.
/// </summary>
public sealed partial class SyncWindowService(
    IServiceScopeFactory scopes,
    ITenantScopeFactory tenants,
    ImportSignal signal,
    IOptions<SyncOptions> options,
    TimeProvider clock,
    ILogger<SyncWindowService> logger)
{
    /// <summary>How long a window may stay half planned before another tick takes it over. Planning a few hundred connections takes seconds.</summary>
    private static readonly TimeSpan ResumeAfter = TimeSpan.FromMinutes(5);

    private readonly SyncWindowPlanner _planner = new(
        SyncTimeZone.Resolve(options.Value.TimeZone),
        [.. options.Value.EffectiveWindows.Select(w => TimeOnly.ParseExact(w, "HH:mm", CultureInfo.InvariantCulture))],
        options.Value.CatchUp);

    /// <summary>One look at the schedule: close the windows that have finished, plan the one that is due, queue the retries whose wait has passed.</summary>
    public async Task TickAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await CloseFinishedWindowsAsync(now, cancellationToken);
        await PlanDueWindowAsync(now, cancellationToken);
        await QueueRetriesAsync(now, cancellationToken);
    }

    /// <summary>Plans the window that is due at <paramref name="now"/>, if it has not been planned. Returns it, or null when there was nothing to plan (or another replica did).</summary>
    public async Task<SyncWindow?> PlanDueWindowAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (_planner.LatestWindow(now) is not { } due)
        {
            return null;
        }

        Guid windowId;
        List<(Guid TenantId, Guid ConnectionId)> connections;
        var alreadyQueued = 0;
        using (tenants.BeginSystemScope("sync-window-plan"))
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            var existing = await db.SyncWindows.SingleOrDefaultAsync(w => w.WindowAt == due, cancellationToken);
            HashSet<Guid> hasRun = [];
            if (existing is null)
            {
                var window = new SyncWindow { WindowAt = due, CreatedAt = now };
                db.SyncWindows.Add(window);
                try
                {
                    await db.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException exception) when (exception.IsUniqueViolation())
                {
                    return null; // The other replica planned it first.
                }

                windowId = window.Id;
            }
            else if (existing.PlannedAt is null && now - existing.CreatedAt >= ResumeAfter)
            {
                // The process that planned this window stopped before it finished (a deployment, a crash): the connections with no run yet are planned now. The unique index on
                // (connection, window) keeps this safe even if the first planner is still alive.
                windowId = existing.Id;
                var planned = await db.SyncRuns.Where(r => r.WindowId == windowId).Select(r => r.BankConnectionId).ToListAsync(cancellationToken);
                hasRun = [.. planned];
                alreadyQueued = hasRun.Count;
            }
            else
            {
                return null; // Planned, or another replica is planning it right now.
            }

            connections = (await db.BankConnections.Where(c => c.Status != ConnectionStatus.Revoked).Select(c => new { c.TenantId, c.Id }).ToListAsync(cancellationToken))
                .Where(c => !hasRun.Contains(c.Id))
                .Select(c => (c.TenantId, c.Id))
                .ToList();
        }

        SyncMetrics.WindowPlanned();
        var outcomes = new Dictionary<string, int>();
        var queued = new List<(Guid TenantId, Guid RunId)>();
        foreach (var (tenantId, connectionId) in connections)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var outcome = await PlanOneAsync(tenantId, connectionId, SyncTrigger.Scheduled, now, due, windowId, cancellationToken);
            outcomes[outcome.Reason] = outcomes.GetValueOrDefault(outcome.Reason) + 1;
            SyncMetrics.ConnectionPlanned(outcome.Reason);
            if (outcome.RunId is { } runId)
            {
                queued.Add((tenantId, runId));
            }
        }

        SyncWindow? recorded;
        using (tenants.BeginSystemScope("sync-window-plan"))
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            recorded = await db.SyncWindows.SingleAsync(w => w.Id == windowId, cancellationToken);
            recorded.Connections = alreadyQueued + queued.Count;
            recorded.PlannedAt = now;
            recorded.SkippedNotUsable = outcomes.GetValueOrDefault(Reasons.NotUsable);
            recorded.SkippedBackoff = outcomes.GetValueOrDefault(Reasons.Backoff);
            recorded.SkippedBudget = outcomes.GetValueOrDefault(Reasons.Budget);
            recorded.SkippedInProgress = outcomes.GetValueOrDefault(Reasons.InProgress);
            await db.SaveChangesAsync(cancellationToken);
        }

        foreach (var (tenantId, runId) in queued)
        {
            signal.Enqueue(tenantId, runId, null); // Unattended: no PSU context.
        }

        LogWindowPlanned(logger, windowId, queued.Count, connections.Count - queued.Count);

        return recorded;
    }

    /// <summary>Queues a <c>Retry</c> run for each usable connection whose backoff has passed, whose budget has room and that has no run in flight.</summary>
    public async Task<int> QueueRetriesAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<(Guid TenantId, Guid ConnectionId)> due;
        using (tenants.BeginSystemScope("sync-retry-plan"))
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            due = (await db.BankConnections.Where(c => c.Status == ConnectionStatus.Active && c.NextAttemptAt != null && c.NextAttemptAt <= now && (c.ValidUntil == null || c.ValidUntil > now)).Select(c => new { c.TenantId, c.Id }).ToListAsync(cancellationToken))
                .Select(c => (c.TenantId, c.Id))
                .ToList();
        }

        var queued = 0;
        foreach (var (tenantId, connectionId) in due)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if ((await PlanOneAsync(tenantId, connectionId, SyncTrigger.Retry, now, null, null, cancellationToken)).RunId is { } runId)
            {
                signal.Enqueue(tenantId, runId, null);
                queued++;
            }
        }

        return queued;
    }

    /// <summary>Closes every window whose runs have all ended: the counts across families, and nothing else, are stored on its row.</summary>
    public async Task<int> CloseFinishedWindowsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var closed = 0;
        using var system = tenants.BeginSystemScope("sync-window-close");
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        // A window still being planned has no runs yet and would look finished. One whose planner never came back (it is no longer due, so nobody resumes it) is closed after the catch-up time.
        var abandoned = now - options.Value.CatchUp;
        foreach (var window in await db.SyncWindows.Where(w => w.FinishedAt == null && (w.PlannedAt != null || w.CreatedAt < abandoned)).ToListAsync(cancellationToken))
        {
            if (await db.SyncRuns.AnyAsync(r => r.WindowId == window.Id && (r.Status == SyncRunStatus.Queued || r.Status == SyncRunStatus.Running), cancellationToken))
            {
                continue;
            }

            var totals = await db.SyncRuns.Where(r => r.WindowId == window.Id)
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    Succeeded = g.Count(r => r.Status == SyncRunStatus.Succeeded),
                    Failed = g.Count(r => r.Status == SyncRunStatus.Failed || r.Status == SyncRunStatus.Partial),
                    New = g.Sum(r => r.TxNew),
                    Updated = g.Sum(r => r.TxUpdated),
                    Reconciled = g.Sum(r => r.TxReconciled),
                    Cancelled = g.Sum(r => r.TxCancelled),
                    Missing = g.Sum(r => r.TxMissing),
                    Unattended = g.Count(r => r.Unattended),
                })
                .SingleOrDefaultAsync(cancellationToken);
            window.Succeeded = totals?.Succeeded ?? 0;
            window.Failed = totals?.Failed ?? 0;
            window.TxNew = totals?.New ?? 0;
            window.TxUpdated = totals?.Updated ?? 0;
            window.TxReconciled = totals?.Reconciled ?? 0;
            window.TxCancelled = totals?.Cancelled ?? 0;
            window.TxMissing = totals?.Missing ?? 0;
            window.BudgetUsed = totals?.Unattended ?? 0;
            window.FinishedAt = now;
            window.DurationMs = (int)Math.Min((now - window.CreatedAt).TotalMilliseconds, int.MaxValue);
            await db.SaveChangesAsync(cancellationToken);
            closed++;
            LogWindowClosed(logger, window.Id, window.Connections, window.Succeeded, window.Failed);

            // A window in which nothing succeeded is the signal for "the sync job failed".
            var failed = window.Connections > 0 && window.Succeeded == 0;
            SyncMetrics.WindowClosed(failed);
            if (failed)
            {
                logger.WindowFailed(window.Id, window.Connections, window.Failed);
            }
        }

        return closed;
    }

    /// <summary>The reasons a connection is skipped in a window. They are what the window row and the metrics count.</summary>
    public static class Reasons
    {
        public const string Queued = "queued";
        public const string NotUsable = "not-usable";
        public const string Backoff = "backoff";
        public const string Budget = "budget";
        public const string InProgress = "in-progress";
        public const string Failed = "failed";
    }

    private readonly record struct Outcome(string Reason, Guid? RunId = null);

    /// <summary>One connection, in its own tenant scope and context: queue a run, or say why not. A failure here is this connection's alone.</summary>
    private async Task<Outcome> PlanOneAsync(Guid tenantId, Guid connectionId, SyncTrigger trigger, DateTimeOffset now, DateTimeOffset? window, Guid? windowId, CancellationToken cancellationToken)
    {
        try
        {
            using var tenant = tenants.BeginTenantScope(tenantId);
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            var connection = await db.BankConnections.AsNoTracking().SingleAsync(c => c.Id == connectionId, cancellationToken);
            if (trigger == SyncTrigger.Scheduled)
            {
                // Once per window: what S11 alerts on for consents that end soon or have ended.
                switch (connection.StatusAt(now))
                {
                    case ConnectionStatus.Expiring or ConnectionStatus.ExpiringSoon:
                        logger.Expiring(connectionId, (int)Math.Ceiling((connection.ValidUntil!.Value - now).TotalDays));
                        break;
                    case ConnectionStatus.Expired or ConnectionStatus.Revoked:
                        logger.Expired(connectionId, connection.StatusAt(now).ToString());
                        break;
                }
            }

            if (!connection.IsUsableAt(now))
            {
                return new Outcome(Reasons.NotUsable);
            }

            if (connection.NextAttemptAt > now)
            {
                return new Outcome(Reasons.Backoff);
            }

            if (await db.SyncRuns.AnyAsync(r => r.BankConnectionId == connectionId && (r.Status == SyncRunStatus.Queued || r.Status == SyncRunStatus.Running), cancellationToken))
            {
                return new Outcome(Reasons.InProgress);
            }

            if (!await scope.ServiceProvider.GetRequiredService<UnattendedBudget>().HasRoomAsync(connectionId, cancellationToken))
            {
                return new Outcome(Reasons.Budget);
            }

            var run = new SyncRun { BankConnectionId = connectionId, Trigger = trigger, StartedAt = now, Status = SyncRunStatus.Queued, ScheduledFor = window, WindowId = windowId };
            db.SyncRuns.Add(run);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (exception.IsUniqueViolation())
            {
                return new Outcome(Reasons.InProgress); // Another replica queued this window's run for the connection.
            }

            return new Outcome(Reasons.Queued, run.Id);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            // Only the type: the message of a database exception can carry a stored value.
            LogPlanFailed(logger, connectionId, exception.GetType().Name);

            return new Outcome(Reasons.Failed);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Sync window {WindowId} planned: {Queued} runs queued, {Skipped} connections skipped")]
    private static partial void LogWindowPlanned(ILogger logger, Guid windowId, int queued, int skipped);

    [LoggerMessage(Level = LogLevel.Information, Message = "Sync window {WindowId} closed: {Connections} connections, {Succeeded} succeeded, {Failed} failed")]
    private static partial void LogWindowClosed(ILogger logger, Guid windowId, int connections, int succeeded, int failed);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Planning a sync run for connection {ConnectionId} failed ({ExceptionType})")]
    private static partial void LogPlanFailed(ILogger logger, Guid connectionId, string exceptionType);
}

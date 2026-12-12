using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application;
using Mottainai.Web.Application.Banking.Import;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Infrastructure.Banking.Import;

/// <summary>
/// Takes the import runs that are due and runs them (docs/decisions/0007-import-execution-model.md). The queue is the <c>sync_runs</c> table: a run is due when it is <c>Queued</c> or when it is
/// <c>Running</c> under a lease that has expired, which means its worker died (a deploy, a restart, a crash). Taking a run is an update guarded by the row version, so two replicas can never run
/// the same one: the loser skips it. While a run works, its lease is renewed from a separate context. A graceful shutdown puts the run back to <c>Queued</c>; either way the next worker resumes
/// it, which is safe because importing is idempotent. Listing runs across families is the one documented use of the system scope here; each run is then worked in its own tenant scope and
/// its own database context. Nothing financial is logged.
/// </summary>
public sealed partial class ImportQueueProcessor(
    IServiceScopeFactory scopes,
    ITenantScopeFactory tenants,
    ImportSignal signal,
    IOptions<ImportOptions> options,
    TimeProvider clock,
    ILogger<ImportQueueProcessor> logger)
{
    /// <summary>Takes and runs every run that is due now. Returns how many it took.</summary>
    public async Task<int> ProcessDueAsync(CancellationToken cancellationToken)
    {
        List<(Guid TenantId, Guid RunId)> due;
        using (tenants.BeginSystemScope("import-queue"))
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            var now = clock.GetUtcNow();
            due = (await db.SyncRuns
                    .Where(r => r.Status == SyncRunStatus.Queued || (r.Status == SyncRunStatus.Running && r.LeaseUntil != null && r.LeaseUntil < now))
                    .OrderBy(r => r.StartedAt)
                    .Take(50)
                    .Select(r => new { r.TenantId, r.Id })
                    .ToListAsync(cancellationToken))
                .Select(r => (r.TenantId, r.Id))
                .ToList();
        }

        var taken = 0;
        foreach (var (tenantId, runId) in due)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await RunOneAsync(tenantId, runId, cancellationToken))
            {
                taken++;
            }
        }

        return taken;
    }

    private async Task<bool> RunOneAsync(Guid tenantId, Guid runId, CancellationToken cancellationToken)
    {
        using var tenant = tenants.BeginTenantScope(tenantId);

        var attempt = await ClaimAsync(runId, cancellationToken);
        if (attempt is not { } claimed)
        {
            return false;
        }

        var psu = claimed == 1 ? signal.TakePsu(runId) : null;
        using var renewal = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var renewing = RenewLeaseAsync(tenantId, runId, renewal.Token);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ConnectionImporter>().RunAsync(runId, psu, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The application is stopping: give the run back, so the next worker (here after the restart, or another replica) takes it from the start.
            await RequeueAsync(runId);
            LogRequeued(logger, runId);
        }
        catch (Exception exception)
        {
            // Only the type: the message of a database exception can carry a stored value.
            LogRunFailed(logger, runId, exception.GetType().Name);
            await FailAsync(runId, "unexpected");
        }
        finally
        {
            await renewal.CancelAsync();
            await renewing;
        }

        return true;
    }

    /// <summary>Moves a due run to <c>Running</c> under a new lease. Returns its attempt number, or null when it is not due any more or another worker took it first.</summary>
    private async Task<int?> ClaimAsync(Guid runId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var now = clock.GetUtcNow();
        var run = await db.SyncRuns.SingleOrDefaultAsync(r => r.Id == runId, cancellationToken);
        if (run is null || !IsDue(run, now))
        {
            return null;
        }

        if (run.Status == SyncRunStatus.Running && run.Attempt >= options.Value.MaxAttempts)
        {
            run.Status = SyncRunStatus.Failed;
            run.ErrorCode = "too-many-attempts";
            run.FinishedAt = now;
            run.LeaseUntil = null;
        }
        else
        {
            run.Status = SyncRunStatus.Running;
            run.LeaseUntil = now + options.Value.Lease;
            run.Attempt++;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another replica took it between the read and the save.
            return null;
        }

        return run.Status == SyncRunStatus.Running ? run.Attempt : null;
    }

    private static bool IsDue(SyncRun run, DateTimeOffset now) =>
        run.Status == SyncRunStatus.Queued || (run.Status == SyncRunStatus.Running && run.LeaseUntil is { } lease && lease < now);

    private async Task RenewLeaseAsync(Guid tenantId, Guid runId, CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(options.Value.LeaseRenewal, clock);
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                using var tenant = tenants.BeginTenantScope(tenantId);
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
                var run = await db.SyncRuns.SingleOrDefaultAsync(r => r.Id == runId, cancellationToken);
                if (run is not { Status: SyncRunStatus.Running })
                {
                    return;
                }

                run.LeaseUntil = clock.GetUtcNow() + options.Value.Lease;
                try
                {
                    await db.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateConcurrencyException)
                {
                    // The run itself wrote at the same moment; the next tick renews.
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The run ended.
        }
        catch (Exception exception)
        {
            LogRenewalFailed(logger, runId, exception.GetType().Name);
        }
    }

    private Task RequeueAsync(Guid runId) =>
        UpdateAsync(runId, run =>
        {
            if (run.Status == SyncRunStatus.Running)
            {
                run.Status = SyncRunStatus.Queued;
                run.LeaseUntil = null;
            }
        });

    private Task FailAsync(Guid runId, string code) =>
        UpdateAsync(runId, run =>
        {
            if (run.Status == SyncRunStatus.Running)
            {
                run.Status = SyncRunStatus.Failed;
                run.ErrorCode = code;
                run.FinishedAt = clock.GetUtcNow();
                run.LeaseUntil = null;
            }
        });

    /// <summary>Not cancellable: it runs while the application is shutting down.</summary>
    private async Task UpdateAsync(Guid runId, Action<SyncRun> change)
    {
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            var run = await db.SyncRuns.SingleOrDefaultAsync(r => r.Id == runId, CancellationToken.None);
            if (run is null)
            {
                return;
            }

            change(run);
            try
            {
                await db.SaveChangesAsync(CancellationToken.None);

                return;
            }
            catch (DbUpdateConcurrencyException)
            {
                // The renewal wrote in between: read the row again.
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Import run {RunId} given back to the queue: the application is stopping")]
    private static partial void LogRequeued(ILogger logger, Guid runId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Import run {RunId} failed unexpectedly ({ExceptionType})")]
    private static partial void LogRunFailed(ILogger logger, Guid runId, string exceptionType);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Lease renewal of import run {RunId} failed ({ExceptionType})")]
    private static partial void LogRenewalFailed(ILogger logger, Guid runId, string exceptionType);
}

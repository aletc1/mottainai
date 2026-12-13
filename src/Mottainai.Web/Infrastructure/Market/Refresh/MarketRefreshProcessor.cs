using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Claims and runs the queued refresh runs. The run row is the lock (ADR 0009 pattern): a claim is an update guarded by the row version, so two replicas cannot both take a run, and the filtered
/// unique index lets only one run of a kind and scope be <c>Running</c>. A lease, renewed while the job runs, lets another replica take over a run whose owner died. Nothing here logs a symbol,
/// a price or a message: ids, kinds, scopes and technical codes.
/// </summary>
public sealed class MarketRefreshProcessor(
    IServiceScopeFactory scopes,
    IEnumerable<IMarketRefreshJob> jobs,
    MarketHealthStore healthStore,
    IOptions<MarketOptions> options,
    TimeProvider clock,
    ILogger<MarketRefreshProcessor> logger)
{
    /// <summary>Takes the runs that are due (queued, or running with an expired lease) one after the other and returns how many ended.</summary>
    public async Task<int> ProcessDueAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        List<Guid> due;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            due = await db.MarketRefreshRuns.Where(r => r.Status == MarketRunStatus.Queued || (r.Status == MarketRunStatus.Running && r.LeaseUntil < now))
                .OrderBy(r => r.CreatedAt).Select(r => r.Id).Take(20).ToListAsync(cancellationToken);
        }

        var ended = 0;
        foreach (var id in due)
        {
            ended += await RunAsync(id, cancellationToken) ? 1 : 0;
        }

        return ended;
    }

    private async Task<bool> RunAsync(Guid id, CancellationToken cancellationToken)
    {
        var run = await ClaimAsync(id, cancellationToken);
        if (run is null)
        {
            return false;
        }

        var job = jobs.FirstOrDefault(j => j.Kind == run.Kind);
        var started = clock.GetUtcNow();
        using var renewal = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var renewing = RenewLeaseAsync(id, renewal.Token);
        JobResult? result = null;
        string? code = null;
        try
        {
            result = job is null ? throw new MarketSourceException("market", "no-job") : await job.RunAsync(run, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The application is stopping: give the run back so the next worker takes it from the start.
            await FinishAsync(id, MarketRunStatus.Queued, null, null, CancellationToken.None);

            return false;
        }
        catch (MarketSourceException ex)
        {
            code = ex.Code;
        }
        catch (Exception exception)
        {
            // Only the type: the message of a database or HTTP exception can carry a stored value or a symbol list.
            code = $"unexpected-{exception.GetType().Name}";
        }
        finally
        {
            await renewal.CancelAsync();
            await renewing;
        }

        var status = code is null ? MarketRunStatus.Succeeded : MarketRunStatus.Failed;
        await FinishAsync(id, status, result, code, CancellationToken.None);
        MarketMetrics.RunFinished(run.Kind, status, clock.GetUtcNow() - started, result?.Ok ?? 0, result?.Failed ?? 0, result?.Skipped ?? 0);
        if (code is not null)
        {
            logger.RunFailed(id, run.Kind.ToString(), run.Scope, code);
        }

        await healthStore.SaveAsync(CancellationToken.None);

        return true;
    }

    private async Task<MarketRefreshRun?> ClaimAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var run = await db.MarketRefreshRuns.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        var now = clock.GetUtcNow();
        if (run is null || run.Status is MarketRunStatus.Succeeded or MarketRunStatus.Failed || (run.Status == MarketRunStatus.Running && run.LeaseUntil >= now))
        {
            return null;
        }

        if (run.Attempt >= options.Value.MaxAttempts)
        {
            (run.Status, run.FinishedAt, run.ErrorCode) = (MarketRunStatus.Failed, now, "too-many-attempts");
            await TrySaveAsync(db, cancellationToken);

            return null;
        }

        (run.Status, run.StartedAt, run.LeaseUntil, run.Attempt) = (MarketRunStatus.Running, run.StartedAt ?? now, now + options.Value.Lease, run.Attempt + 1);

        return await TrySaveAsync(db, cancellationToken) ? run : null;
    }

    // The loser of a claim (the row version moved, or another run of the kind and scope is Running) just skips: the run stays queued for the next poll.
    private static async Task<bool> TrySaveAsync(MottainaiDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);

            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return false;
        }
    }

    private async Task FinishAsync(Guid id, MarketRunStatus status, JobResult? result, string? code, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var run = await db.MarketRefreshRuns.FirstAsync(r => r.Id == id, cancellationToken);
        run.Status = status;
        run.LeaseUntil = null;
        if (status != MarketRunStatus.Queued)
        {
            (run.FinishedAt, run.ErrorCode) = (clock.GetUtcNow(), code);
            if (result is not null)
            {
                (run.Total, run.Ok, run.Failed, run.Skipped) = (result.Total, result.Ok, result.Failed, result.Skipped);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task RenewLeaseAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(options.Value.LeaseRenewal, clock);
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
                var run = await db.MarketRefreshRuns.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
                if (run is not { Status: MarketRunStatus.Running })
                {
                    return;
                }

                run.LeaseUntil = clock.GetUtcNow() + options.Value.Lease;
                if (!await TrySaveAsync(db, cancellationToken))
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The job ended.
        }
    }
}

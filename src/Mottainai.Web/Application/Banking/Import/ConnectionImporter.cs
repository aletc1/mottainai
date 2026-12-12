using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Application.Banking.Sync;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Banking.Import;

/// <summary>
/// Runs one queued import (<see cref="SyncRun"/>) of one connection: each of its accounts in turn, recording what every one did. One account failing does not stop the others, and the
/// failure is visible (<see cref="SyncRunAccount.ErrorCode"/>). A session that is over (expired, revoked) stops the run, because every other account would fail the same way, and the
/// connection's status says so. It runs inside an open tenant scope and is resumable: importing is idempotent, so an account that did not finish is simply imported again.
/// Nothing financial is logged: ids, counts and technical codes only (an exception's message can carry a stored value, so only its type is).
/// </summary>
public sealed partial class ConnectionImporter(IAppDbContext db, IServiceScopeFactory scopes, ISyncSettings settings, TimeProvider clock, ILogger<ConnectionImporter> logger)
{
    // The longest wait a bank asked for during this run (a run is one instance: the importer is scoped to it).
    private TimeSpan? _retryAfter;

    private DateTimeOffset _startedAt;

    private bool _unattended;

    public async Task<SyncRunStatus> RunAsync(Guid runId, PsuContext? psu, CancellationToken cancellationToken)
    {
        var run = await db.SyncRuns.AsNoTracking().SingleAsync(r => r.Id == runId, cancellationToken);
        var connection = await db.BankConnections.SingleAsync(c => c.Id == run.BankConnectionId, cancellationToken);
        var connector = await db.EbApplications.SingleAsync(a => a.Id == connection.EbApplicationId, cancellationToken);
        var now = clock.GetUtcNow();
        _startedAt = now;
        _unattended = run.Unattended || psu is null;

        // Whether the bank will be called without a person present is decided, and stored, before the first call, so the daily count can never fall short.
        // A run that ends at once because the connection cannot be used makes no bank call, so it spends none of the budget.
        var canCallBank = connection.IsUsableAt(now) && connector is { Status: EbApplicationStatus.Active, EbAppId: not null, KeyVaultKeyName: not null };
        if (psu is null && !run.Unattended && canCallBank)
        {
            await UpdateRunAsync(runId, tracked => tracked.Unattended = true, cancellationToken);
        }

        db.AuditLog.Add(AuditEntries.Create(run.RequestedByUserId, "import.started", now, nameof(SyncRun), run.Id.ToString(), new { trigger = run.Trigger.ToString(), attempt = run.Attempt }));
        await db.SaveChangesAsync(cancellationToken);

        if (!connection.IsUsableAt(now) || connector is not { Status: EbApplicationStatus.Active, EbAppId: { } applicationId, KeyVaultKeyName: { } keyName })
        {
            return await FinishAsync(run, connection, "connection-not-usable", sessionEnded: null, psuRejected: false, cancellationToken);
        }

        var bank = new BankConnector(applicationId, keyName);
        var aspsp = new AspspRef(connection.AspspName, connection.AspspCountry);
        var psuState = new PsuState(psu);
        var initial = run.Trigger == SyncTrigger.Callback;

        // Only the accounts this connection imports: an account a family member's other connection already imports is linked here but not imported twice.
        var linked = db.BankConnectionAccounts.Where(l => l.BankConnectionId == connection.Id).Select(l => l.BankAccountId);
        var accountIds = await db.BankAccounts.Where(a => a.BankConnectionId == connection.Id && a.IsActive && linked.Contains(a.Id)).OrderBy(a => a.CreatedAt).Select(a => a.Id).ToListAsync(cancellationToken);
        var done = (await db.SyncRunAccounts.Where(r => r.SyncRunId == run.Id && r.Status == SyncRunStatus.Succeeded).Select(r => r.BankAccountId).ToListAsync(cancellationToken)).ToHashSet();

        var queue = new Queue<Guid>(accountIds);
        var seen = new HashSet<Guid>(done);
        string? sessionEnded = null;
        while (queue.TryDequeue(out var accountId))
        {
            if (!seen.Add(accountId))
            {
                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (sessionEnded is not null)
            {
                await RecordAsync(run, accountId, SyncRunStatus.Failed, sessionEnded, cancellationToken);

                continue;
            }

            var outcome = await ImportOneAsync(run, connection, new AccountImportRequest(accountId, bank, aspsp, psuState, initial, run.Id), cancellationToken);
            sessionEnded = outcome.EndsRun;
            if (outcome.ImportAlso is { } extra)
            {
                queue.Enqueue(extra);
            }
        }

        // The bank rejected the PSU headers mid-run: what was asked after that was asked without a person present.
        return await FinishAsync(run, connection, runCode: null, sessionEnded, psuRejected: psu is not null && psuState.Current is null, cancellationToken);
    }

    private async Task<(string? EndsRun, Guid? ImportAlso)> ImportOneAsync(SyncRun run, BankConnection connection, AccountImportRequest request, CancellationToken cancellationToken)
    {
        var row = await db.SyncRunAccounts.SingleOrDefaultAsync(r => r.SyncRunId == run.Id && r.BankAccountId == request.AccountId, cancellationToken);
        if (row is null)
        {
            row = new SyncRunAccount { SyncRunId = run.Id, BankAccountId = request.AccountId };
            db.SyncRunAccounts.Add(row);
        }

        // A resumed run starts the account over: what it had stored is found again and not stored twice, so its counts are this attempt's.
        row.Status = SyncRunStatus.Running;
        row.StartedAt = clock.GetUtcNow();
        row.FinishedAt = null;
        row.TxNew = row.TxUpdated = row.TxSkipped = row.TxReconciled = row.TxCancelled = row.TxMissing = 0;
        row.OldestBookingDate = row.NewestBookingDate = null;
        row.Strategy = row.ErrorCode = null;
        await db.SaveChangesAsync(cancellationToken);

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<AccountImporter>().ImportAsync(request, cancellationToken);
            if (result.DuplicateOfAccountId is { } twinId)
            {
                // The merge removes this account's rows (this one included) only once it has worked; when it refuses (the new row holds data) the row stays and records the failure.
                var importTwin = await MergeDuplicateAsync(connection, request.AccountId, twinId, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);

                return (null, importTwin ? twinId : null);
            }

            row.Status = SyncRunStatus.Succeeded;
            row.TxNew = result.New;
            row.TxUpdated = result.Updated;
            row.TxSkipped = result.Skipped;
            row.TxReconciled = result.Reconciled;
            row.TxCancelled = result.Cancelled;
            row.TxMissing = result.Missing;
            row.OldestBookingDate = result.Oldest;
            row.NewestBookingDate = result.Newest;
            row.Strategy = result.Strategy;
            row.ErrorCode = result.SoftErrorCode;
            row.FinishedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(cancellationToken);

            return (null, null);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            LogAccountFailed(logger, run.Id, request.AccountId, exception.GetType().Name);
            var code = ImportErrorCodes.From(exception);
            row.Status = SyncRunStatus.Failed;
            row.ErrorCode = code;
            row.FinishedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(cancellationToken);

            // The bank refuses everything for a while, or the session is over: the other accounts would only fail the same way.
            if (exception is AspspRateLimitedException { RetryAfter: { } asked } && asked > (_retryAfter ?? TimeSpan.Zero))
            {
                _retryAfter = asked;
            }

            return (ImportErrorCodes.EndsSession(exception) || exception is AspspRateLimitedException ? code : null, null);
        }
    }

    /// <summary>
    /// The bank's account turned out to be one the family already has under another identification hash (same IBAN hash): its links move to that account and the new row goes. The account that
    /// remains is imported by this connection only when its previous source can no longer import. Returns whether the remaining account is now this connection's to import.
    /// </summary>
    private async Task<bool> MergeDuplicateAsync(BankConnection connection, Guid duplicateId, Guid twinId, CancellationToken cancellationToken)
    {
        if (await db.Transactions.AnyAsync(t => t.BankAccountId == duplicateId, cancellationToken))
        {
            // Never merge rows that hold data: that is a person's decision.
            throw new InvalidOperationException("duplicate-iban");
        }

        var duplicate = await db.BankAccounts.SingleAsync(a => a.Id == duplicateId, cancellationToken);
        var twin = await db.BankAccounts.SingleAsync(a => a.Id == twinId, cancellationToken);
        var twinLinks = await db.BankConnectionAccounts.Where(l => l.BankAccountId == twinId).ToListAsync(cancellationToken);

        foreach (var link in await db.BankConnectionAccounts.Where(l => l.BankAccountId == duplicateId).ToListAsync(cancellationToken))
        {
            db.BankConnectionAccounts.Remove(link);
            if (twinLinks.All(t => t.BankConnectionId != link.BankConnectionId))
            {
                db.BankConnectionAccounts.Add(new BankConnectionAccount { TenantId = link.TenantId, BankConnectionId = link.BankConnectionId, BankAccountId = twinId, EbAccountUid = link.EbAccountUid });
            }
        }

        var source = await db.BankConnections.SingleOrDefaultAsync(c => c.Id == twin.BankConnectionId, cancellationToken);
        var takesOver = source is null || !source.IsUsableAt(clock.GetUtcNow());
        if (takesOver)
        {
            twin.BankConnectionId = connection.Id;
            twin.EbAccountUid = duplicate.EbAccountUid;
        }

        db.BankAccountHolders.RemoveRange(await db.BankAccountHolders.Where(h => h.BankAccountId == duplicateId).ToListAsync(cancellationToken));
        db.SyncRunAccounts.RemoveRange(await db.SyncRunAccounts.Where(r => r.BankAccountId == duplicateId).ToListAsync(cancellationToken));
        await db.SaveChangesAsync(cancellationToken);

        db.BankAccounts.Remove(duplicate);
        db.AuditLog.Add(AuditEntries.Create(null, "bank.account_merged", clock.GetUtcNow(), nameof(BankAccount), twinId.ToString(), new { duplicateId, takesOver }));

        return takesOver && twin.IsActive;
    }

    private async Task RecordAsync(SyncRun run, Guid accountId, SyncRunStatus status, string code, CancellationToken cancellationToken)
    {
        var row = await db.SyncRunAccounts.SingleOrDefaultAsync(r => r.SyncRunId == run.Id && r.BankAccountId == accountId, cancellationToken);
        if (row is null)
        {
            row = new SyncRunAccount { SyncRunId = run.Id, BankAccountId = accountId, StartedAt = clock.GetUtcNow() };
            db.SyncRunAccounts.Add(row);
        }

        row.Status = status;
        row.ErrorCode = code;
        row.FinishedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<SyncRunStatus> FinishAsync(SyncRun run, BankConnection connection, string? runCode, string? sessionEnded, bool psuRejected, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var rows = await db.SyncRunAccounts.AsNoTracking().Where(r => r.SyncRunId == run.Id).ToListAsync(cancellationToken);
        var failures = rows.Where(r => r.Status == SyncRunStatus.Failed).ToList();
        var status = runCode is not null || (rows.Count > 0 && failures.Count == rows.Count)
            ? SyncRunStatus.Failed
            : failures.Count > 0 ? SyncRunStatus.Partial : SyncRunStatus.Succeeded;
        var code = runCode ?? failures.Select(r => r.ErrorCode).FirstOrDefault();

        if (rows.Any(r => r.Status == SyncRunStatus.Succeeded))
        {
            connection.LastSyncAt = now;
        }

        if (code != "connection-not-usable")
        {
            connection.LastErrorCode = code; // A run queued before the bank ended the session must not hide why (the attention list reads session-revoked).
        }

        ConnectionBackoff.Record(connection, status, code, sessionEnded is "session-expired" or "session-revoked", _retryAfter, now, settings);
        if (sessionEnded is "session-expired")
        {
            connection.Status = ConnectionStatus.Expired;
        }
        else if (sessionEnded is "session-revoked")
        {
            connection.Status = ConnectionStatus.Revoked;
        }

        db.AuditLog.Add(AuditEntries.Create(
            run.RequestedByUserId,
            status == SyncRunStatus.Failed ? "import.failed" : "import.finished",
            now,
            nameof(SyncRun),
            run.Id.ToString(),
            new { status = status.ToString(), @new = rows.Sum(r => r.TxNew), updated = rows.Sum(r => r.TxUpdated), skipped = rows.Sum(r => r.TxSkipped), reconciled = rows.Sum(r => r.TxReconciled), cancelled = rows.Sum(r => r.TxCancelled), missing = rows.Sum(r => r.TxMissing), accounts = rows.Count, failed = failures.Count, code }));
        await db.SaveChangesAsync(cancellationToken);

        await UpdateRunAsync(
            run.Id,
            tracked =>
            {
                tracked.Status = status;
                tracked.FinishedAt = now;
                tracked.LeaseUntil = null;
                tracked.TxNew = rows.Sum(r => r.TxNew);
                tracked.TxUpdated = rows.Sum(r => r.TxUpdated);
                tracked.TxSkipped = rows.Sum(r => r.TxSkipped);
                tracked.TxReconciled = rows.Sum(r => r.TxReconciled);
                tracked.TxCancelled = rows.Sum(r => r.TxCancelled);
                tracked.TxMissing = rows.Sum(r => r.TxMissing);
                tracked.ErrorCode = code;
                tracked.DurationMs = (int)Math.Min((now - _startedAt).TotalMilliseconds, int.MaxValue);
                tracked.Unattended |= psuRejected;
            },
            cancellationToken);
        LogRunFinished(logger, run.Id, status, rows.Count, failures.Count);

        SyncMetrics.RunFinished(
            run.Trigger, status, code, now - _startedAt, _unattended || psuRejected,
            rows.Sum(r => r.TxNew), rows.Sum(r => r.TxUpdated), rows.Sum(r => r.TxReconciled), rows.Sum(r => r.TxCancelled), rows.Sum(r => r.TxMissing));
        if (connection.Status is ConnectionStatus.Expired or ConnectionStatus.Revoked)
        {
            logger.Expired(connection.Id, connection.Status.ToString());
        }
        else if (status != SyncRunStatus.Succeeded && connection.ConsecutiveFailures >= BankConnection.FailuresForAttention)
        {
            logger.NeedsAttention(connection.Id, connection.ConsecutiveFailures, code);
        }

        return status;
    }

    /// <summary>
    /// The lease renewal updates the same row from another context while the run works, which bumps its row version: this reloads and tries again instead of losing the final result.
    /// </summary>
    private async Task UpdateRunAsync(Guid runId, Action<SyncRun> change, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var tracked = await db.SyncRuns.SingleAsync(r => r.Id == runId, cancellationToken);
            change(tracked);
            try
            {
                await db.SaveChangesAsync(cancellationToken);

                return;
            }
            catch (DbUpdateConcurrencyException exception) when (attempt < 5)
            {
                foreach (var entry in exception.Entries)
                {
                    await entry.ReloadAsync(cancellationToken);
                }
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Import run {RunId}: account {AccountId} failed ({ExceptionType})")]
    private static partial void LogAccountFailed(ILogger logger, Guid runId, Guid accountId, string exceptionType);

    [LoggerMessage(Level = LogLevel.Information, Message = "Import run {RunId} finished {Status}: {Accounts} accounts, {Failed} failed")]
    private static partial void LogRunFinished(ILogger logger, Guid runId, SyncRunStatus status, int accounts, int failed);
}

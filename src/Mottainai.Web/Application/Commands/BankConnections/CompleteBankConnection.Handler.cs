using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Application.Banking.Import;
using Mottainai.Web.Application.Commands.Connectors;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Banking;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Application.Commands.BankConnections;

public sealed class CompleteBankConnectionHandler(
    IAppDbContext db,
    ICurrentUser current,
    ICurrentPsu psu,
    IBankDataProvider provider,
    IImportSignal signal,
    TimeProvider clock) : IRequestHandler<CompleteBankConnection, ValueTask<Result<CompletedConnectionDto>>>
{
    public const string StateInvalid = "state-invalid";

    public async ValueTask<Result<CompletedConnectionDto>> Handle(CompleteBankConnection request, CancellationToken cancellationToken)
    {
        if (current.UserId is not { } userId)
        {
            return Result.Fail<CompletedConnectionDto>(ErrorKind.Forbidden, "not-signed-in");
        }

        var now = clock.GetUtcNow();

        // Every way a state can be wrong answers the same, so the response says nothing about which one it was; the audit trail keeps the reason (a code, never the state).
        if (!AuthorisationState.LooksValid(request.State))
        {
            return await RejectAsync(userId, null, "malformed", now, cancellationToken);
        }

        var hash = AuthorisationState.Hash(request.State!);
        var authorisation = await db.BankAuthorisations.SingleOrDefaultAsync(a => a.StateHash == hash, cancellationToken);
        if (authorisation is null)
        {
            // Another family's state is not visible through the tenant filter, so it lands here too.
            return await RejectAsync(userId, null, "unknown", now, cancellationToken);
        }

        if (authorisation.UserId != userId)
        {
            // A state is for the person who started it. It is burned, so it cannot be tried again by anybody.
            authorisation.ConsumedAt = now;
            authorisation.OutcomeCode = "wrong-user";

            return await RejectAsync(userId, authorisation, "wrong-user", now, cancellationToken);
        }

        if (!authorisation.CanBeUsedAt(now))
        {
            return await RejectAsync(userId, authorisation, authorisation.ConsumedAt is null ? "expired" : "reused", now, cancellationToken);
        }

        // Single use: it is consumed and saved before anything is asked of the bank, and two simultaneous callbacks cannot both do it (the row version).
        authorisation.ConsumedAt = now;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            // Another callback with the same state won the race. The row this one changed is stale and would make the next save fail the same way: forget it before recording the rejection.
            foreach (var entry in exception.Entries)
            {
                entry.State = EntityState.Detached;
            }

            return await RejectAsync(userId, null, "reused", now, cancellationToken);
        }

        if (!string.IsNullOrEmpty(request.Error) || string.IsNullOrEmpty(request.Code))
        {
            // The person cancelled at the bank, or the bank failed: not an attack and not worth an error page, but nothing is created.
            return await FailAsync(authorisation, userId, string.IsNullOrEmpty(request.Error) ? "no-code" : "bank-error", ErrorKind.Invalid, "bank.callback_error", now, cancellationToken);
        }

        var connector = await db.EbApplications.SingleOrDefaultAsync(a => a.Id == authorisation.EbApplicationId, cancellationToken);
        if (connector is not { Status: EbApplicationStatus.Active })
        {
            return await FailAsync(authorisation, userId, "connector-unavailable", ErrorKind.Conflict, "bank.callback_error", now, cancellationToken);
        }

        // Exactly one POST /sessions, never retried: the code is single use.
        BankSession session;
        var call = new BankCall(AspspCatalog.ToBankConnector(connector), new AspspRef(authorisation.AspspName, authorisation.AspspCountry), psu.Current);
        try
        {
            session = await provider.CompleteAuthorisationAsync(call, request.Code, cancellationToken);
        }
        catch (BankProviderException exception)
        {
            return await FailAsync(authorisation, userId, "session-failed", ErrorKind.Unavailable, "bank.session_failed", now, cancellationToken, ConnectorFailures.CodeOf(exception));
        }

        try
        {
            return Result.Ok(await PersistAsync(authorisation, connector, session, userId, now, cancellationToken));
        }
        catch
        {
            // The bank holds a session we could not record: end it rather than leave an authorisation nobody can see or revoke.
            await TryRevokeAsync(call, session.SessionId);
            throw;
        }
    }

    private async Task<CompletedConnectionDto> PersistAsync(
        BankAuthorisation authorisation, EbApplication connector, BankSession session, Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var connection = authorisation.BankConnectionId is { } existingId
            ? await db.BankConnections.SingleOrDefaultAsync(c => c.Id == existingId, cancellationToken)
            : null;
        var reconnected = connection is not null;
        if (connection is null)
        {
            connection = new BankConnection
            {
                EbApplicationId = connector.Id,
                OwnerUserId = userId,
                AspspName = authorisation.AspspName,
                AspspCountry = authorisation.AspspCountry,
                PsuType = authorisation.PsuType,
                CreatedAt = now,
            };
            db.BankConnections.Add(connection);
        }

        connection.EbSessionId = session.SessionId;
        connection.ValidUntil = session.ValidUntil ?? authorisation.ValidUntil;
        connection.Status = ConnectionStatus.Active;
        connection.LastErrorCode = null;
        connection.ConsecutiveFailures = 0;
        connection.NextAttemptAt = null;

        var (accounts, duplicates, skipped) = await LinkAccountsAsync(connection, session, userId, connector.TenantId, now, cancellationToken);

        // The full history is usually available for about an hour after authorising, so the import starts now, with this person's PSU headers (in memory only).
        var run = new SyncRun { BankConnectionId = connection.Id, Trigger = SyncTrigger.Callback, RequestedByUserId = userId, StartedAt = now, Status = SyncRunStatus.Queued };
        db.SyncRuns.Add(run);
        authorisation.OutcomeCode = "connected";
        db.AuditLog.Add(AuditEntries.Create(
            userId, reconnected ? "bank.reconnected" : "bank.connected", now, nameof(BankConnection), connection.Id.ToString(), new { accounts, duplicates, skipped }));
        await db.SaveChangesAsync(cancellationToken);
        signal.Enqueue(run.TenantId, run.Id, psu.Current);

        return new CompletedConnectionDto(connection.Id, reconnected, accounts, duplicates, skipped);
    }

    /// <summary>
    /// One real account is one row whoever connected it, found by the bank's stable identification hash. A new account starts with the connecting person as its only holder. An account another
    /// family member's usable connection already imports gets a link only: it is the same account, and importing it twice would double every movement.
    /// </summary>
    private async Task<(int Accounts, int Duplicates, int Skipped)> LinkAccountsAsync(
        BankConnection connection, BankSession session, Guid userId, Guid tenantId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var keyed = session.Accounts.Select(a => (Ref: a, Key: a.IdentificationHash ?? "uid:" + a.Uid)).ToList();
        var keys = keyed.Select(a => a.Key).ToList();
        var known = await db.BankAccounts.Where(a => keys.Contains(a.EbIdentificationHash)).ToListAsync(cancellationToken);
        var sourceIds = known.Select(a => a.BankConnectionId).OfType<Guid>().Distinct().ToList();
        var sources = await db.BankConnections.Where(c => sourceIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken);
        var links = await db.BankConnectionAccounts.Where(l => l.BankConnectionId == connection.Id).ToListAsync(cancellationToken);

        var present = new HashSet<Guid>();
        var duplicates = 0;
        var skipped = 0;
        foreach (var (reference, key) in keyed)
        {
            var account = known.FirstOrDefault(a => a.EbIdentificationHash == key);
            if (account is null)
            {
                if (!TryCurrency(reference.Currency, out var currency))
                {
                    // "There is no default currency": an account whose currency the bank did not say is not guessed.
                    skipped++;
                    continue;
                }

                account = new BankAccount
                {
                    TenantId = tenantId,
                    BankConnectionId = connection.Id,
                    EbIdentificationHash = key,
                    EbAccountUid = reference.Uid,
                    CashAccountType = reference.CashAccountType,
                    Currency = currency,
                    Product = reference.Product,
                    Kind = KindOf(reference.CashAccountType),
                };
                db.BankAccounts.Add(account);
                db.BankAccountHolders.Add(new BankAccountHolder { TenantId = tenantId, BankAccountId = account.Id, UserId = userId, Share = 1m });
                known.Add(account);
            }
            else if (account.BankConnectionId == connection.Id || !(account.BankConnectionId is { } sourceId && (sources.GetValueOrDefault(sourceId)?.IsUsableAt(now) ?? false)))
            {
                // This connection is (or becomes) the one that imports the account: it was its own, or the previous source can no longer import.
                account.BankConnectionId = connection.Id;
                account.EbAccountUid = reference.Uid;
            }
            else
            {
                duplicates++;
            }

            present.Add(account.Id);
            var link = links.FirstOrDefault(l => l.BankAccountId == account.Id);
            if (link is null)
            {
                db.BankConnectionAccounts.Add(new BankConnectionAccount { TenantId = tenantId, BankConnectionId = connection.Id, BankAccountId = account.Id, EbAccountUid = reference.Uid });
            }
            else
            {
                link.EbAccountUid = reference.Uid;
            }
        }

        // An account the bank no longer grants: its link goes, so it does not count against the connector's capacity.
        db.BankConnectionAccounts.RemoveRange(links.Where(l => !present.Contains(l.BankAccountId)));

        return (present.Count, duplicates, skipped);
    }

    private static bool TryCurrency(string? code, out Currency currency)
    {
        try
        {
            currency = Currency.Of(code ?? "");

            return true;
        }
        catch (ArgumentException)
        {
            currency = default;

            return false;
        }
    }

    private static AccountKind KindOf(string? cashAccountType) =>
        cashAccountType?.ToUpperInvariant() switch
        {
            "CARD" => AccountKind.Card,
            "SVGS" => AccountKind.Savings,
            "CACC" or "TRAN" or "CASH" => AccountKind.Current,
            _ => AccountKind.Other,
        };

    private async Task<Result<CompletedConnectionDto>> RejectAsync(Guid userId, BankAuthorisation? authorisation, string reason, DateTimeOffset now, CancellationToken cancellationToken)
    {
        db.AuditLog.Add(AuditEntries.Create(userId, "bank.callback_rejected", now, authorisation is null ? null : nameof(BankAuthorisation), authorisation?.Id.ToString(), new { reason }));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Fail<CompletedConnectionDto>(ErrorKind.Invalid, StateInvalid);
    }

    private async Task<Result<CompletedConnectionDto>> FailAsync(
        BankAuthorisation authorisation, Guid userId, string outcome, ErrorKind kind, string action, DateTimeOffset now, CancellationToken cancellationToken, string? providerCode = null)
    {
        authorisation.OutcomeCode = outcome;
        db.AuditLog.Add(AuditEntries.Create(userId, action, now, nameof(BankAuthorisation), authorisation.Id.ToString(), new { outcome, providerCode }));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Fail<CompletedConnectionDto>(kind, outcome);
    }

    private async Task TryRevokeAsync(BankCall call, string sessionId)
    {
        try
        {
            await provider.RevokeSessionAsync(call, sessionId, CancellationToken.None);
        }
        catch (BankProviderException)
        {
            // Nothing more can be done: the original failure is the one that matters.
        }
    }
}

using System.Linq.Expressions;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Connectors;

public sealed class DeleteConnectorHandler(
    IAppDbContext db,
    ICurrentUser current,
    ICurrentPsu psu,
    IBankDataProvider provider,
    IConnectorKeyService keys,
    TimeProvider clock) : IRequestHandler<DeleteConnector, ValueTask<Result>>
{
    private const int BatchSize = 1000;

    public async ValueTask<Result> Handle(DeleteConnector request, CancellationToken cancellationToken)
    {
        var connector = await db.EbApplications.SingleOrDefaultAsync(a => a.Id == request.ConnectorId && a.Status != EbApplicationStatus.Deleted, cancellationToken);
        if (connector is null)
        {
            return Result.Fail(ErrorKind.NotFound, "connector-not-found");
        }

        if (!ConnectorRules.IsOperatedBy(connector, current.UserId) && !current.IsOwner)
        {
            return Result.Fail(ErrorKind.Forbidden, "not-allowed");
        }

        var connections = await db.BankConnections.Where(c => c.EbApplicationId == connector.Id).ToListAsync(cancellationToken);
        var (revoked, revokeFailures) = await RevokeSessionsAsync(connector, connections, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        // The key goes only after the sessions are revoked (it signs the revocations). If the vault refuses, the connector stays and the person can try again.
        if (connector.KeyVaultKeyName is { } keyName)
        {
            try
            {
                await keys.DeleteAsync(keyName, cancellationToken);
            }
            catch (BankProviderException)
            {
                return Result.Fail(ErrorKind.Unavailable, "key-delete-failed");
            }
        }

        var now = clock.GetUtcNow();
        db.AuditLog.Add(AuditEntries.Create(current.UserId, "connector.deleted", now, nameof(EbApplication), connector.Id.ToString(), new { dataDeleted = request.DeleteData, revoked, revokeFailures }));

        if (request.DeleteData)
        {
            await DeleteDataAsync(connector, connections, cancellationToken);
            db.EbApplications.Remove(connector);
        }
        else
        {
            // The application id is released so the same one can be registered again; the row stays only to say where the kept data came from.
            connector.Status = EbApplicationStatus.Deleted;
            connector.DeletedAt = now;
            connector.KeyVaultKeyName = null;
            connector.PublicCertificatePem = null;
            connector.EbAppId = null;
        }

        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok();
    }

    private async Task<(int Revoked, int Failures)> RevokeSessionsAsync(EbApplication connector, List<BankConnection> connections, CancellationToken cancellationToken)
    {
        var revoked = 0;
        var failures = 0;
        foreach (var connection in connections.Where(c => c.Status != ConnectionStatus.Revoked))
        {
            if (connection.EbSessionId is { } sessionId && connector.EbAppId is { } applicationId && connector.KeyVaultKeyName is { } keyName)
            {
                try
                {
                    var call = new BankCall(new BankConnector(applicationId, keyName), new AspspRef(connection.AspspName, connection.AspspCountry), connection.OwnerUserId == current.UserId ? psu.Current : null);
                    await provider.RevokeSessionAsync(call, sessionId, cancellationToken);
                    revoked++;
                }
                catch (BankProviderException)
                {
                    // An expired or already revoked session is as good as revoked, and one bank being down must not keep the family from deleting its connector.
                    failures++;
                }
            }

            connection.Status = ConnectionStatus.Revoked;
        }

        return (revoked, failures);
    }

    /// <summary>
    /// Deletes in an order the foreign keys accept. Raw SQL and bulk deletes are banned on tenant data (they skip the tenant guard), so transactions, the largest table,
    /// go in batches through the context.
    /// </summary>
    private async Task DeleteDataAsync(EbApplication connector, List<BankConnection> connections, CancellationToken cancellationToken)
    {
        var connectionIds = connections.Select(c => c.Id).ToList();
        var ownAccounts = await db.BankAccounts.Where(a => a.BankConnectionId != null && connectionIds.Contains(a.BankConnectionId.Value)).ToListAsync(cancellationToken);
        var ownAccountIds = ownAccounts.Select(a => a.Id).ToList();

        // An account that a connection of another connector also grants (a joint account connected by both members) keeps its data and changes source.
        var otherLinks = await db.BankConnectionAccounts
            .Where(l => ownAccountIds.Contains(l.BankAccountId) && !connectionIds.Contains(l.BankConnectionId))
            .ToListAsync(cancellationToken);
        var reassigned = new HashSet<Guid>();
        foreach (var link in otherLinks.GroupBy(l => l.BankAccountId).Select(g => g.First()))
        {
            var account = ownAccounts.Single(a => a.Id == link.BankAccountId);
            account.BankConnectionId = link.BankConnectionId;
            account.EbAccountUid = link.EbAccountUid;
            reassigned.Add(account.Id);
        }

        var doomed = ownAccounts.Where(a => !reassigned.Contains(a.Id)).Select(a => a.Id).ToList();

        // A card billed to an account that goes keeps its purchases and loses the link to it.
        foreach (var card in await db.BankAccounts.Where(a => a.SettlementAccountId != null && doomed.Contains(a.SettlementAccountId.Value)).ToListAsync(cancellationToken))
        {
            card.SettlementAccountId = null;
        }

        await RemoveInBatchesAsync(db.Transactions, t => doomed.Contains(t.BankAccountId), cancellationToken);
        await RemoveInBatchesAsync(db.Balances, b => doomed.Contains(b.BankAccountId), cancellationToken);

        var runIds = await db.SyncRuns.Where(r => connectionIds.Contains(r.BankConnectionId)).Select(r => r.Id).ToListAsync(cancellationToken);
        db.SyncRunAccounts.RemoveRange(await db.SyncRunAccounts.Where(r => runIds.Contains(r.SyncRunId) || doomed.Contains(r.BankAccountId)).ToListAsync(cancellationToken));
        db.BankAccountHolders.RemoveRange(await db.BankAccountHolders.Where(h => doomed.Contains(h.BankAccountId)).ToListAsync(cancellationToken));
        db.BankConnectionAccounts.RemoveRange(await db.BankConnectionAccounts.Where(l => connectionIds.Contains(l.BankConnectionId)).ToListAsync(cancellationToken));
        db.BankAuthorisations.RemoveRange(await db.BankAuthorisations.Where(a => a.EbApplicationId == connector.Id).ToListAsync(cancellationToken));
        await db.SaveChangesAsync(cancellationToken);

        db.BankAccounts.RemoveRange(ownAccounts.Where(a => doomed.Contains(a.Id)));
        db.SyncRuns.RemoveRange(await db.SyncRuns.Where(r => connectionIds.Contains(r.BankConnectionId)).ToListAsync(cancellationToken));
        await db.SaveChangesAsync(cancellationToken);

        db.BankConnections.RemoveRange(connections);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task RemoveInBatchesAsync<T>(DbSet<T> set, Expression<Func<T, bool>> predicate, CancellationToken cancellationToken)
        where T : class
    {
        while (true)
        {
            var batch = await set.Where(predicate).Take(BatchSize).ToListAsync(cancellationToken);
            if (batch.Count == 0)
            {
                return;
            }

            set.RemoveRange(batch);
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}

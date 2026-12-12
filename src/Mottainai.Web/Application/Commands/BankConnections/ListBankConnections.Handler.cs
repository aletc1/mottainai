using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.BankConnections;

public sealed class ListBankConnectionsHandler(IAppDbContext db, IUserAccountStore users, ICurrentUser current, TimeProvider clock)
    : IRequestHandler<ListBankConnections, ValueTask<IReadOnlyList<BankConnectionDto>>>
{
    public async ValueTask<IReadOnlyList<BankConnectionDto>> Handle(ListBankConnections request, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var connections = await db.BankConnections.OrderBy(c => c.AspspName).ThenBy(c => c.CreatedAt).ToListAsync(cancellationToken);
        var connectors = await db.EbApplications.ToDictionaryAsync(a => a.Id, a => a.DisplayName, cancellationToken);
        var owners = (await users.GetUsersAsync(connections.Select(c => c.OwnerUserId).Distinct().ToList(), cancellationToken)).ToDictionary(u => u.Id);
        var accountCounts = await db.BankConnectionAccounts.GroupBy(l => l.BankConnectionId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

        // The most recent run of each connection.
        var latestRuns = (await db.SyncRuns
                .Where(r => r.StartedAt == db.SyncRuns.Where(x => x.BankConnectionId == r.BankConnectionId).Max(x => x.StartedAt))
                .ToListAsync(cancellationToken))
            .GroupBy(r => r.BankConnectionId)
            .ToDictionary(g => g.Key, g => g.First());

        return connections
            .Select(c =>
            {
                var status = c.StatusAt(now);
                latestRuns.TryGetValue(c.Id, out var run);

                return new BankConnectionDto(
                    c.Id,
                    c.AspspName,
                    c.AspspCountry,
                    c.PsuType,
                    c.OwnerUserId,
                    owners.GetValueOrDefault(c.OwnerUserId)?.DisplayName,
                    c.EbApplicationId,
                    connectors.GetValueOrDefault(c.EbApplicationId) ?? "",
                    status.ToString(),
                    status is ConnectionStatus.Active or ConnectionStatus.Expiring or ConnectionStatus.ExpiringSoon or ConnectionStatus.RateLimited && c.ValidUntil is { } until ? (int)Math.Ceiling((until - now).TotalDays) : null,
                    c.ValidUntil,
                    c.LastSyncAt,
                    c.LastErrorCode,
                    c.ConsecutiveFailures,
                    c.NextAttemptAt,
                    accountCounts.GetValueOrDefault(c.Id),
                    c.OwnerUserId == current.UserId,
                    c.Status != ConnectionStatus.Revoked && (c.OwnerUserId == current.UserId || current.IsOwner),
                    run is null ? null : new SyncRunSummaryDto(run.Id, run.Status.ToString(), run.Trigger.ToString(), run.StartedAt, run.FinishedAt, run.TxNew, run.TxUpdated, run.TxSkipped, run.TxReconciled, run.TxCancelled, run.TxMissing, run.ErrorCode));
            })
            .ToList();
    }
}

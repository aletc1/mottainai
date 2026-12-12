using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Connectors;

public sealed class ListConnectorsHandler(IAppDbContext db, IUserAccountStore users, ICurrentUser current)
    : IRequestHandler<ListConnectors, ValueTask<IReadOnlyList<ConnectorDto>>>
{
    public async ValueTask<IReadOnlyList<ConnectorDto>> Handle(ListConnectors request, CancellationToken cancellationToken)
    {
        var connectors = await db.EbApplications.Where(a => a.Status != EbApplicationStatus.Deleted).OrderBy(a => a.CreatedAt).ToListAsync(cancellationToken);

        // Capacity is what a connector has granted: the accounts of its connections that are not revoked.
        var used = await (from link in db.BankConnectionAccounts
                          join connection in db.BankConnections on link.BankConnectionId equals connection.Id
                          where connection.Status != ConnectionStatus.Revoked
                          group link by connection.EbApplicationId into grouped
                          select new { ConnectorId = grouped.Key, Accounts = grouped.Count() })
            .ToDictionaryAsync(x => x.ConnectorId, x => x.Accounts, cancellationToken);
        var connections = await db.BankConnections.Where(c => c.Status != ConnectionStatus.Revoked)
            .GroupBy(c => c.EbApplicationId)
            .Select(g => new { ConnectorId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ConnectorId, x => x.Count, cancellationToken);

        var owners = (await users.GetUsersAsync(connectors.Select(c => c.OwnerUserId).Distinct().ToList(), cancellationToken)).ToDictionary(u => u.Id);

        return connectors
            .Select(c => new ConnectorDto(
                c.Id,
                c.DisplayName,
                c.OwnerUserId,
                owners.GetValueOrDefault(c.OwnerUserId)?.DisplayName,
                c.Status.ToString(),
                c.AccountCapacity,
                used.GetValueOrDefault(c.Id),
                connections.GetValueOrDefault(c.Id),
                c.KeyVaultKeyName is not null,
                c.OwnerUserId == current.UserId,
                c.OwnerUserId == current.UserId || current.IsOwner,
                c.CreatedAt))
            .ToList();
    }
}

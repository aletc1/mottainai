using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Commands.Connectors;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.BankConnections;

public sealed class StartBankConnectionHandler(IAppDbContext db, ICurrentUser current, AuthorisationStarter starter)
    : IRequestHandler<StartBankConnection, ValueTask<Result<StartedConnectionDto>>>
{
    public async ValueTask<Result<StartedConnectionDto>> Handle(StartBankConnection request, CancellationToken cancellationToken)
    {
        var country = request.Country?.Trim().ToUpperInvariant() ?? "";
        var psuType = request.PsuType?.Trim().ToLowerInvariant() ?? "";
        var name = request.AspspName?.Trim() ?? "";
        if (current.UserId is not { } userId || country.Length != 2 || name.Length is 0 or > 200 || !AuthorisationStarter.PsuTypes.Contains(psuType))
        {
            return Result.Fail<StartedConnectionDto>(ErrorKind.Invalid, "invalid-connection");
        }

        var connector = await db.EbApplications.SingleOrDefaultAsync(a => a.Id == request.ConnectorId && a.Status != EbApplicationStatus.Deleted, cancellationToken);
        if (connector is null)
        {
            return Result.Fail<StartedConnectionDto>(ErrorKind.NotFound, "connector-not-found");
        }

        if (!ConnectorRules.IsOperatedBy(connector, userId))
        {
            return Result.Fail<StartedConnectionDto>(ErrorKind.Forbidden, "not-connector-owner");
        }

        if (connector.Status != EbApplicationStatus.Active)
        {
            return Result.Fail<StartedConnectionDto>(ErrorKind.Conflict, "connector-not-active");
        }

        // Same bank and same person: the bank allows one active authorisation per person (Redsys), so a second connection, through this connector or another, would end the first.
        // The person reconnects instead.
        if (await db.BankConnections.AnyAsync(c => c.OwnerUserId == userId && c.AspspName == name && c.AspspCountry == country && c.Status != ConnectionStatus.Revoked, cancellationToken))
        {
            return Result.Fail<StartedConnectionDto>(ErrorKind.Conflict, "connection-exists");
        }

        var used = await (from link in db.BankConnectionAccounts
                          join connection in db.BankConnections on link.BankConnectionId equals connection.Id
                          where connection.EbApplicationId == connector.Id && connection.Status != ConnectionStatus.Revoked
                          select link).CountAsync(cancellationToken);
        if (used >= connector.AccountCapacity)
        {
            return Result.Fail<StartedConnectionDto>(ErrorKind.Conflict, "connector-full");
        }

        return await starter.StartAsync(connector, name, country, psuType, reconnectConnectionId: null, cancellationToken);
    }
}

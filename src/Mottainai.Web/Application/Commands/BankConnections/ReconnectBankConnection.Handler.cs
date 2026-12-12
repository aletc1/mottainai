using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.BankConnections;

public sealed class ReconnectBankConnectionHandler(IAppDbContext db, ICurrentUser current, AuthorisationStarter starter)
    : IRequestHandler<ReconnectBankConnection, ValueTask<Result<StartedConnectionDto>>>
{
    public async ValueTask<Result<StartedConnectionDto>> Handle(ReconnectBankConnection request, CancellationToken cancellationToken)
    {
        var connection = await db.BankConnections.SingleOrDefaultAsync(c => c.Id == request.ConnectionId, cancellationToken);
        if (connection is null)
        {
            return Result.Fail<StartedConnectionDto>(ErrorKind.NotFound, "connection-not-found");
        }

        if (connection.OwnerUserId != current.UserId)
        {
            return Result.Fail<StartedConnectionDto>(ErrorKind.Forbidden, "not-connection-owner");
        }

        var connector = await db.EbApplications.SingleOrDefaultAsync(a => a.Id == connection.EbApplicationId, cancellationToken);
        if (connector is not { Status: EbApplicationStatus.Active })
        {
            return Result.Fail<StartedConnectionDto>(ErrorKind.Conflict, "connector-not-active");
        }

        return await starter.StartAsync(connector, connection.AspspName, connection.AspspCountry, connection.PsuType ?? "personal", connection.Id, cancellationToken);
    }
}

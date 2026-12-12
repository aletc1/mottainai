using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.BankConnections;

public sealed class RevokeBankConnectionHandler(IAppDbContext db, ICurrentUser current, ICurrentPsu psu, IBankDataProvider provider, TimeProvider clock)
    : IRequestHandler<RevokeBankConnection, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(RevokeBankConnection request, CancellationToken cancellationToken)
    {
        var connection = await db.BankConnections.SingleOrDefaultAsync(c => c.Id == request.ConnectionId, cancellationToken);
        if (connection is null)
        {
            return Result.Fail(ErrorKind.NotFound, "connection-not-found");
        }

        if (connection.OwnerUserId != current.UserId && !current.IsOwner)
        {
            return Result.Fail(ErrorKind.Forbidden, "not-allowed");
        }

        if (connection.Status == ConnectionStatus.Revoked)
        {
            return Result.Ok();
        }

        var connector = await db.EbApplications.SingleAsync(a => a.Id == connection.EbApplicationId, cancellationToken);
        if (connection.EbSessionId is { } sessionId && connector is { Status: EbApplicationStatus.Active })
        {
            try
            {
                var call = new BankCall(AspspCatalog.ToBankConnector(connector), new AspspRef(connection.AspspName, connection.AspspCountry), connection.OwnerUserId == current.UserId ? psu.Current : null);
                await provider.RevokeSessionAsync(call, sessionId, cancellationToken);
            }
            catch (Exception exception) when (exception is SessionExpiredException or SessionRevokedException or ConsentInvalidException)
            {
                // Already over at the bank: that is what was asked for.
            }
            catch (BankProviderException)
            {
                // Still alive at the bank, so it is not marked revoked: the person can try again.
                return Result.Fail(ErrorKind.Unavailable, "revoke-failed");
            }
        }

        connection.Status = ConnectionStatus.Revoked;
        db.AuditLog.Add(AuditEntries.Create(current.UserId, "bank.revoked", clock.GetUtcNow(), nameof(BankConnection), connection.Id.ToString()));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok();
    }
}

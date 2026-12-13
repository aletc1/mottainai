using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.OAuth;

namespace Mottainai.Web.Application.Commands.ConnectedApps;

public sealed class RevokeConnectedAppHandler(IConnectedApps apps, ICurrentUser current, IAppDbContext db, TimeProvider clock) : IRequestHandler<RevokeConnectedApp, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(RevokeConnectedApp request, CancellationToken cancellationToken)
    {
        if (current.UserId is not { } userId)
        {
            return Result.Fail(ErrorKind.Forbidden, "no-family");
        }

        var revoked = Guid.TryParse(request.Id, out _) ? await apps.RevokeAsync(userId, request.Id, cancellationToken) : null;
        if (revoked is null)
        {
            return Result.Fail(ErrorKind.NotFound, "connection-not-found");
        }

        db.AuditLog.Add(AuditEntries.Create(userId, "mcp.connection.revoked", clock.GetUtcNow(), "mcp_connection", request.Id, new { origin = "Mcp", by = "owner" }));
        await db.SaveChangesAsync(cancellationToken);
        return Result.Ok();
    }
}

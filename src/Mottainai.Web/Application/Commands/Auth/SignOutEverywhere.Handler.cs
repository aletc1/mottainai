using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Auth;

public sealed class SignOutEverywhereHandler(ICurrentUser current, ISessionRevoker sessions, IAppDbContext db, TimeProvider clock)
    : IRequestHandler<SignOutEverywhere, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(SignOutEverywhere request, CancellationToken cancellationToken)
    {
        if (current.UserId is not { } userId)
        {
            return Result.Fail(ErrorKind.Forbidden, "no-session");
        }

        await sessions.RevokeAllAsync(userId, cancellationToken);
        if (current.TenantId is not null)
        {
            db.AuditLog.Add(AuditEntries.Create(userId, "auth.logout_all", clock.GetUtcNow()));
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result.Ok();
    }
}

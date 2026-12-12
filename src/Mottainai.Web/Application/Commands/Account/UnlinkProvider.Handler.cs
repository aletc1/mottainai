using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Account;

public sealed class UnlinkProviderHandler(IUserAccountStore users, IAppDbContext db, ICurrentUser current, TimeProvider clock)
    : IRequestHandler<UnlinkProvider, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(UnlinkProvider request, CancellationToken cancellationToken)
    {
        if (current.UserId is not { } userId)
        {
            return Result.Fail(ErrorKind.Forbidden, "no-session");
        }

        if (!AuthProviders.IsKnown(request.Provider))
        {
            return Result.Fail(ErrorKind.Invalid, "unknown-provider");
        }

        if (!await users.HasLoginForProviderAsync(userId, request.Provider, cancellationToken))
        {
            return Result.Fail(ErrorKind.NotFound, "provider-not-linked");
        }

        // Without a way to sign in the person would lock themselves out.
        if (await users.CountLoginsAsync(userId, cancellationToken) <= 1)
        {
            return Result.Fail(ErrorKind.Conflict, "last-provider");
        }

        await users.RemoveLoginAsync(userId, request.Provider, cancellationToken);
        if (current.TenantId is not null)
        {
            db.AuditLog.Add(AuditEntries.Create(userId, "provider.unlinked", clock.GetUtcNow(), details: new { provider = request.Provider }));
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result.Ok();
    }
}

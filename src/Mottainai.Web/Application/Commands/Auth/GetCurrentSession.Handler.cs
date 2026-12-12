using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Auth;

public sealed class GetCurrentSessionHandler(ICurrentUser current, IUserAccountStore users, IAppDbContext db)
    : IRequestHandler<GetCurrentSession, ValueTask<Result<SessionDto>>>
{
    public async ValueTask<Result<SessionDto>> Handle(GetCurrentSession request, CancellationToken cancellationToken)
    {
        if (current.UserId is not { } userId)
        {
            return Result.Fail<SessionDto>(ErrorKind.Forbidden, "no-session");
        }

        var found = await users.GetUsersAsync([userId], cancellationToken);
        var user = found.Count > 0 ? found[0] : null;
        if (user is null)
        {
            return Result.Fail<SessionDto>(ErrorKind.NotFound, "user-not-found");
        }

        TenantDto? tenant = null;
        string? role = null;
        if (current.TenantId is not null)
        {
            // The tenant scope of this request is already open (TenantScopeMiddleware).
            var name = await db.Tenants.Select(t => t.Name).SingleOrDefaultAsync(cancellationToken);
            tenant = name is null ? null : new TenantDto(current.TenantId.Value, name);
            role = (await db.TenantMembers.Where(m => m.UserId == userId).Select(m => (Domain.Enums.MemberRole?)m.Role).SingleOrDefaultAsync(cancellationToken))?.ToString();
        }

        var isAdmin = await users.IsPlatformAdminAsync(userId, cancellationToken);
        return Result.Ok(new SessionDto(new UserDto(user.Id, user.DisplayName, user.Email), tenant, role, user.Providers, isAdmin));
    }
}

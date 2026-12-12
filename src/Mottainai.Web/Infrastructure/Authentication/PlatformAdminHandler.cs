using Microsoft.AspNetCore.Authorization;
using Mottainai.Web.Application.Accounts;

namespace Mottainai.Web.Infrastructure.Authentication;

/// <summary>Checked against the database on every request, so removing an administrator takes effect at once.</summary>
public sealed class PlatformAdminHandler(ICurrentUser current, IUserAccountStore users) : AuthorizationHandler<PlatformAdminRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PlatformAdminRequirement requirement)
    {
        if (current.UserId is { } userId && await users.IsPlatformAdminAsync(userId, CancellationToken.None))
        {
            context.Succeed(requirement);
        }
    }
}

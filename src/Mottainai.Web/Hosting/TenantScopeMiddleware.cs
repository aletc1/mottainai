using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.Web.Hosting;

/// <summary>
/// Opens the tenant scope of S3 from the signed-in person, for the rest of the request. The tenant comes from the session ticket (or, for a person who got a
/// family after signing in, from their membership); the role is read from the database every time, so a changed role or a removed member is felt at once.
/// A person with no family (the platform administrator before creating one) gets no scope: any tenant query would throw.
/// </summary>
public sealed class TenantScopeMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ITenantScopeFactory scopes, IPreTenantLookups lookups, IAppDbContext db)
    {
        var user = context.User;
        if (user.Identity?.IsAuthenticated != true || !Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            await next(context);
            return;
        }

        var hadTenantClaim = Guid.TryParse(user.FindFirstValue(AuthClaims.TenantId), out var tenantId);
        if (!hadTenantClaim)
        {
            tenantId = (await lookups.FindMembershipAsync(userId, context.RequestAborted))?.TenantId ?? Guid.Empty;
        }

        if (tenantId == Guid.Empty)
        {
            await next(context);
            return;
        }

        using var scope = scopes.BeginTenantScope(tenantId);
        var role = await db.TenantMembers.Where(m => m.UserId == userId).Select(m => (Domain.Enums.MemberRole?)m.Role).SingleOrDefaultAsync(context.RequestAborted);
        if (role is null)
        {
            // The membership is gone (removed from the family): the session is not valid any more.
            await context.SignOutAsync(AuthSchemes.Cookie);
            await ProblemResponses.WriteAsync(context, StatusCodes.Status401Unauthorized, "unauthenticated");
            return;
        }

        var extra = new ClaimsIdentity();
        extra.AddClaim(new Claim(ClaimTypes.Role, role.Value.ToString()));
        if (!hadTenantClaim)
        {
            extra.AddClaim(new Claim(AuthClaims.TenantId, tenantId.ToString("D")));
        }

        user.AddIdentity(extra);
        await next(context);
    }
}

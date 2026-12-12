using System.Security.Claims;

namespace Mottainai.Web.Infrastructure.Authentication;

/// <summary>The principal stored in the session ticket: our own user and tenant ids, nothing from the provider. The role is read from the database on every request.</summary>
public static class SessionPrincipalFactory
{
    public static ClaimsPrincipal Create(Guid userId, Guid? tenantId)
    {
        var identity = new ClaimsIdentity(AuthSchemes.Cookie);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, userId.ToString("D")));
        if (tenantId is { } tenant)
        {
            identity.AddClaim(new Claim(AuthClaims.TenantId, tenant.ToString("D")));
        }

        return new ClaimsPrincipal(identity);
    }
}

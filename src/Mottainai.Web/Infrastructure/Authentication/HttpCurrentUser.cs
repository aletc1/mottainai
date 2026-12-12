using System.Security.Claims;
using Mottainai.Web.Application.Accounts;

namespace Mottainai.Web.Infrastructure.Authentication;

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid? UserId => Guid.TryParse(accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public bool IsOwner => accessor.HttpContext?.User.IsInRole(nameof(Domain.Enums.MemberRole.Owner)) == true;

    public Guid? TenantId => Guid.TryParse(accessor.HttpContext?.User.FindFirstValue(AuthClaims.TenantId), out var id) ? id : null;
}

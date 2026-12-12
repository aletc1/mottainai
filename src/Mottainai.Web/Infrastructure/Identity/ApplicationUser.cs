using Microsoft.AspNetCore.Identity;

namespace Mottainai.Web.Infrastructure.Identity;

/// <summary>
/// A person who signs in. ASP.NET Identity tables are global (a user is looked up before any tenant is known); the link to a family is
/// <c>tenant_members</c>. Sign-in and endpoints arrive in S4.
/// </summary>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    public ApplicationUser() => Id = Guid.CreateVersion7();
}

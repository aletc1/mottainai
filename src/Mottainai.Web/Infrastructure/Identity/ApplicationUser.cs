using Microsoft.AspNetCore.Identity;

namespace Mottainai.Web.Infrastructure.Identity;

/// <summary>
/// A person who signs in with Google or Microsoft (no password: <c>password_hash</c> is always null, enforced by a check constraint). ASP.NET Identity
/// tables are global because a user is looked up before any tenant is known; the link to a family is <c>tenant_members</c>. The e-mail is display
/// only and is never used to find or link an account ([0005](docs/decisions/0005-external-identity-providers.md)).
/// </summary>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    public ApplicationUser() => Id = Guid.CreateVersion7();

    public string? DisplayName { get; set; }
}

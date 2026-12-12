namespace Mottainai.Web.Application.Accounts;

/// <summary>The signed-in person of the current request, taken from the session. The tenant scope is opened from <see cref="TenantId"/> before a handler runs.</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }

    Guid? TenantId { get; }
}

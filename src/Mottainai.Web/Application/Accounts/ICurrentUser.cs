namespace Mottainai.Web.Application.Accounts;

/// <summary>The signed-in person of the current request, taken from the session. The tenant scope is opened from <see cref="TenantId"/> before a handler runs.</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }

    Guid? TenantId { get; }

    /// <summary>True for a family Owner. The role is read from the database on every request, so a changed role is felt at once.</summary>
    bool IsOwner { get; }
}

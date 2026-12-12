namespace Mottainai.Web.Infrastructure.Identity;

/// <summary>A user who may create families at <c>/admin</c>. Not a tenant concept (no tenant_id) and gives no access to any family's data.</summary>
public sealed class PlatformAdmin
{
    public Guid UserId { get; init; }

    public DateTimeOffset GrantedAt { get; init; }
}

namespace Mottainai.Web.Application.Tenancy;

/// <summary>
/// Which tenant the current unit of work belongs to. There are exactly two ways to reach tenant data: a tenant scope (one tenant) or
/// the explicit system scope (see <see cref="ITenantScopeFactory"/>). With neither, a query or a save throws.
/// </summary>
public interface ITenantContext
{
    /// <summary>True inside a system scope: filters are lifted and every write must name its tenant.</summary>
    bool IsSystem { get; }

    /// <summary>The tenant of the current scope; null in a system scope or when there is no scope.</summary>
    Guid? TenantId { get; }
}

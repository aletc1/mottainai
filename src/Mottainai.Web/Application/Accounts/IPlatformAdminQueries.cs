namespace Mottainai.Web.Application.Accounts;

/// <summary>Cross-tenant metadata for the platform administrator. Runs in the system scope on a DbContext of its own and returns plain values.</summary>
public interface IPlatformAdminQueries
{
    Task<IReadOnlyList<TenantSummary>> ListTenantsAsync(CancellationToken cancellationToken);
}

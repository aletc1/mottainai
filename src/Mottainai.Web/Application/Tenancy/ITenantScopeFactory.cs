namespace Mottainai.Web.Application.Tenancy;

public interface ITenantScopeFactory
{
    /// <summary>Runs the code inside the scope as one tenant. Disposing restores the previous scope. S4 opens it per request from the user's membership.</summary>
    IDisposable BeginTenantScope(Guid tenantId);

    /// <summary>
    /// Background work that must see more than one tenant (the sync job listing tenants, tenant provisioning). The reason is logged;
    /// it must be a fixed technical string, never financial data. Per tenant, open a tenant scope inside it.
    /// </summary>
    IDisposable BeginSystemScope(string reason);
}

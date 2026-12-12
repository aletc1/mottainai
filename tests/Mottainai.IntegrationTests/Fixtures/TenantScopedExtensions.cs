using Mottainai.Web.Domain.Entities;

namespace Mottainai.IntegrationTests.Fixtures;

public static class TenantScopedExtensions
{
    /// <summary>Names the tenant explicitly, as a system-scope write must.</summary>
    public static T WithTenant<T>(this T entity, Guid tenantId)
        where T : ITenantScoped
    {
        entity.TenantId = tenantId;
        return entity;
    }
}

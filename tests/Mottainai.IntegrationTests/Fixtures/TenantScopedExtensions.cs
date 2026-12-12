using Mottainai.Web.Domain.Entities;

namespace Mottainai.IntegrationTests.Fixtures;

public static class TenantScopedExtensions
{
    /// <summary>Gives a new root node its own path, as the tree services do.</summary>
    public static Category WithPath(this Category category)
    {
        category.Path = TreePaths.Root(category.Id);
        return category;
    }

    public static Tag WithPath(this Tag tag)
    {
        tag.Path = TreePaths.Root(tag.Id);
        return tag;
    }

    /// <summary>Names the tenant explicitly, as a system-scope write must.</summary>
    public static T WithTenant<T>(this T entity, Guid tenantId)
        where T : ITenantScoped
    {
        entity.TenantId = tenantId;
        return entity;
    }
}

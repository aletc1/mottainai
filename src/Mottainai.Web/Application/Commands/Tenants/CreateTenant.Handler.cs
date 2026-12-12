using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Categories;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.Tenants;

public sealed class CreateTenantHandler(IAppDbContext db, ITenantScopeFactory scopes) : IRequestHandler<CreateTenant, ValueTask<Guid>>
{
    public async ValueTask<Guid> Handle(CreateTenant request, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Name);

        // The tenant does not exist yet, so there is no tenant scope to run in: this is one of the few legitimate system-scope uses.
        using var scope = scopes.BeginSystemScope("tenant provisioning");

        var tenant = new Tenant { Name = request.Name.Trim() };
        db.Tenants.Add(tenant);

        foreach (var top in CategoryTemplate.TopLevel)
        {
            var parent = ToCategory(tenant.Id, top, parentId: null);
            db.Categories.Add(parent);
            db.Categories.AddRange(top.Children.Select(child => ToCategory(tenant.Id, child, parent.Id)));
        }

        await db.SaveChangesAsync(cancellationToken);

        return tenant.Id;
    }

    private static Category ToCategory(Guid tenantId, CategoryTemplateItem item, Guid? parentId) =>
        new()
        {
            TenantId = tenantId,
            ParentId = parentId,
            Key = item.Key,
            Name = item.Name,
            Kind = item.Kind,
            Nature = item.Nature,
            Icon = item.Icon,
            Color = item.Color,
            SortOrder = item.SortOrder,
        };
}

using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Categories;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.Tenants;

public sealed class CreateTenantHandler(IAppDbContext db, ITenantScopeFactory scopes, TimeProvider clock) : IRequestHandler<CreateTenant, ValueTask<Guid>>
{
    public async ValueTask<Guid> Handle(CreateTenant request, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Name);

        // The tenant does not exist yet, so there is no tenant scope to run in: this is one of the few legitimate system-scope uses.
        using var scope = scopes.BeginSystemScope("tenant provisioning");

        var tenant = new Tenant { Name = request.Name.Trim() };
        db.Tenants.Add(tenant);

        var categories = new List<Category>();
        foreach (var top in CategoryTemplate.TopLevel)
        {
            var parent = ToCategory(tenant.Id, top, parent: null);
            categories.Add(parent);
            categories.AddRange(top.Children.Select(child => ToCategory(tenant.Id, child, parent)));
        }

        db.Categories.AddRange(categories);

        // The family starts with the seed rules; they only classify when it runs them over its history (docs/classification.md).
        var (rules, versions) = SeedRuleInstaller.Build(tenant.Id, clock.GetUtcNow(), categories.Where(c => c.Key is not null).ToDictionary(c => c.Key!, c => c.Id), new HashSet<string>());
        db.ClassificationRules.AddRange(rules);
        db.ClassificationRuleVersions.AddRange(versions);

        await db.SaveChangesAsync(cancellationToken);

        return tenant.Id;
    }

    private static Category ToCategory(Guid tenantId, CategoryTemplateItem item, Category? parent)
    {
        var id = Guid.CreateVersion7();

        return new Category
        {
            Id = id,
            TenantId = tenantId,
            ParentId = parent?.Id,
            Path = parent is null ? TreePaths.Root(id) : TreePaths.Child(parent.Path, id),
            Key = item.Key,
            Name = item.Name,
            Kind = item.Kind,

            // A child that has the same nature as its parent inherits it, so changing the parent's reaches the children.
            Nature = parent is not null && parent.Nature == item.Nature ? null : item.Nature,
            Icon = item.Icon,
            Color = item.Color,
            SortOrder = item.SortOrder,
        };
    }
}

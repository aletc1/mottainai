using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Seeds;

/// <summary>
/// Gives the families that already exist the seed rules that new families get when they are created. It runs in the <c>migrate</c> step, in the explicit system scope (one short unit of work per
/// family, each on its own context), and is idempotent: a seed rule is matched by its key, so nothing is added twice and an edited or disabled rule is left alone. It only adds rules: nothing
/// is classified until a person runs them over the history.
/// </summary>
public static class SeedRuleBackfill
{
    public static async Task<int> ApplyAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var scopes = services.GetRequiredService<ITenantScopeFactory>();
        var clock = services.GetRequiredService<TimeProvider>();

        List<Guid> tenantIds;
        using (scopes.BeginSystemScope("seed-rule-backfill: list families"))
        {
            await using var listing = services.CreateAsyncScope();
            tenantIds = await listing.ServiceProvider.GetRequiredService<MottainaiDbContext>().Tenants.Select(t => t.Id).ToListAsync(cancellationToken);
        }

        var added = 0;
        foreach (var tenantId in tenantIds)
        {
            using var system = scopes.BeginSystemScope("seed-rule-backfill: one family");
            await using var unit = services.CreateAsyncScope();
            var db = unit.ServiceProvider.GetRequiredService<MottainaiDbContext>();

            var categories = (await db.Categories.Where(c => c.TenantId == tenantId && c.Key != null).Select(c => new { Key = c.Key!, c.Id }).ToListAsync(cancellationToken)).ToDictionary(c => c.Key, c => c.Id);
            var existing = (await db.ClassificationRules.Where(r => r.TenantId == tenantId && r.SeedKey != null).Select(r => r.SeedKey!).ToListAsync(cancellationToken)).ToHashSet();
            var now = clock.GetUtcNow();
            var (rules, versions) = SeedRuleInstaller.Build(tenantId, now, categories, existing);
            if (rules.Count == 0)
            {
                continue;
            }

            db.ClassificationRules.AddRange(rules);
            db.ClassificationRuleVersions.AddRange(versions);
            db.AuditLog.Add(new AuditEntry { TenantId = tenantId, Action = "classification.seed-rules.installed", At = now, Details = $"{{\"count\":{rules.Count}}}" });
            await db.SaveChangesAsync(cancellationToken);
            added += rules.Count;
        }

        return added;
    }
}

using System.Text.Json;
using Mottainai.Web.Domain.Classification;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// Builds the seed rules a family does not have yet (matched by <c>SeedKey</c>, so running it twice adds nothing and an edited or disabled seed rule is never put back). A seed rule whose
/// category key the family does not have (it was removed or never existed) is skipped. Pure: the caller saves what it returns.
/// </summary>
public static class SeedRuleInstaller
{
    public static (IReadOnlyList<ClassificationRule> Rules, IReadOnlyList<ClassificationRuleVersion> Versions) Build(Guid tenantId, DateTimeOffset now, IReadOnlyDictionary<string, Guid> categoryIdsByKey, IReadOnlySet<string> existingSeedKeys)
    {
        var rules = new List<ClassificationRule>();
        var versions = new List<ClassificationRuleVersion>();
        foreach (var seed in SeedRules.All)
        {
            if (existingSeedKeys.Contains(seed.Key) || !categoryIdsByKey.TryGetValue(seed.CategoryKey, out var categoryId))
            {
                continue;
            }

            var conditions = seed.Conditions.GetRawText();
            var actions = JsonSerializer.Serialize(seed.MovementType is { } type
                ? new Dictionary<string, object> { ["setCategory"] = categoryId, ["setMovementType"] = type.ToString() }
                : new Dictionary<string, object> { ["setCategory"] = categoryId });

            var rule = new ClassificationRule
            {
                TenantId = tenantId,
                Name = seed.Name,
                Priority = seed.Priority,
                Conditions = conditions,
                Actions = actions,
                IsSystem = true,
                IsActive = true,
                Version = 1,
                SeedKey = seed.Key,
                CreatedAt = now,
                UpdatedAt = now,
            };

            rules.Add(rule);
            versions.Add(new ClassificationRuleVersion { TenantId = tenantId, RuleId = rule.Id, Version = 1, Name = rule.Name, Priority = rule.Priority, IsActive = true, Conditions = conditions, Actions = actions, CreatedAt = now });
        }

        return (rules, versions);
    }
}

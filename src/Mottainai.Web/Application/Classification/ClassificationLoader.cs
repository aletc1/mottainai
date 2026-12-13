using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Categories;

namespace Mottainai.Web.Application.Classification;

/// <summary>Loads the rules and the family's context for the current tenant. A stored rule that no longer parses is left out (and reported), never allowed to stop a classification.</summary>
public sealed class ClassificationLoader(IAppDbContext db)
{
    public async Task<ClassificationRuntime> LoadAsync(CancellationToken cancellationToken)
    {
        var stored = await db.ClassificationRules.AsNoTracking().Where(r => r.IsActive).OrderBy(r => r.Priority).ThenBy(r => r.Id).ToListAsync(cancellationToken);
        var rules = new List<CompiledRule>();
        var invalid = new List<Guid>();
        foreach (var rule in stored)
        {
            var (compiled, _) = RuleParser.Compile(rule.Id, rule.Version, rule.Name, rule.Priority, rule.Conditions, rule.Actions);
            if (compiled is null)
            {
                invalid.Add(rule.Id);
            }
            else
            {
                rules.Add(compiled);
            }
        }

        var categories = new TreeIndex(await db.Categories.AsNoTracking().ToListAsync(cancellationToken));
        var tags = new TreeIndex(await db.Tags.AsNoTracking().ToListAsync(cancellationToken));
        var activeByKey = categories.Nodes.OfType<Domain.Entities.Category>().Where(c => c.IsActive && c.Key != null).ToDictionary(c => c.Key!, c => c.Id);
        var ranges = await db.MccMap.AsNoTracking().ToListAsync(cancellationToken);

        var ownHashes = (await db.BankAccounts.AsNoTracking().Where(a => a.IbanHash != null).Select(a => a.IbanHash).ToListAsync(cancellationToken)).Select(h => h!.Value).ToHashSet();
        var holders = (await db.BankAccountHolders.AsNoTracking().ToListAsync(cancellationToken))
            .GroupBy(h => h.BankAccountId)
            .ToDictionary(g => g.Key, g => (IReadOnlySet<Guid>)g.Select(h => h.UserId).ToHashSet());

        var context = new ClassificationContext
        {
            OwnAccountHashes = ownHashes,
            HoldersByAccount = holders,
            Mcc = new MccResolver(ranges, activeByKey),
            InternalTransferCategoryId = activeByKey.TryGetValue(ProtectedCategories.InternalTransfer, out var transfers) ? transfers : null,
            CategoryKinds = categories.Nodes.OfType<Domain.Entities.Category>().ToDictionary(c => c.Id, c => c.Kind),
            ActiveCategories = categories.Nodes.Where(c => c.IsActive).Select(c => c.Id).ToHashSet(),
            ActiveTags = tags.Nodes.Where(t => t.IsActive).Select(t => t.Id).ToHashSet(),
        };

        return new ClassificationRuntime(rules, context, categories, tags, invalid);
    }
}

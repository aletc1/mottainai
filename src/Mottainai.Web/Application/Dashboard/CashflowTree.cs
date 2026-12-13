using Mottainai.Web.Application.Classification;
using Mottainai.Web.Domain.Categories;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Dashboard;

/// <summary>
/// The category tree read as cash flow: which bucket each category belongs to, by the kind of its root, and the one "uncategorised" part (no category at all, or the family's "uncategorised" node and
/// what hangs from it) so a view never shows two of them.
/// </summary>
public sealed class CashflowTree
{
    private readonly Dictionary<Guid, CashflowEntry> _entries = [];

    public CashflowTree(TreeIndex tree)
    {
        Tree = tree;
        var uncategorised = tree.Nodes.OfType<Category>().FirstOrDefault(c => c.Key == ProtectedCategories.Uncategorised);
        UncategorisedRootId = uncategorised?.Id;
        var uncategorisedIds = uncategorised is null ? new HashSet<Guid>() : tree.SubtreeIds(uncategorised.Id).ToHashSet();

        foreach (var category in tree.Nodes.OfType<Category>())
        {
            if (uncategorisedIds.Contains(category.Id))
            {
                _entries[category.Id] = new CashflowEntry(CashflowBucket.Uncategorised, null, UncategorisedRootId);
                continue;
            }

            var bucket = category.Kind switch
            {
                CategoryKind.Income => CashflowBucket.Income,
                CategoryKind.Transfer => CashflowBucket.Excluded,
                CategoryKind.Saving => CashflowBucket.Saving,
                _ => CashflowBucket.Spending,
            };
            _entries[category.Id] = new CashflowEntry(bucket, tree.EffectiveNature(category.Id), RootOf(category).Id);
        }
    }

    public TreeIndex Tree { get; }

    /// <summary>The family's "uncategorised" node, which stands for the whole merged part; null when it was never created.</summary>
    public Guid? UncategorisedRootId { get; }

    public CashflowEntry Of(Guid? categoryId) =>
        categoryId is { } id && _entries.TryGetValue(id, out var entry) ? entry : new CashflowEntry(CashflowBucket.Uncategorised, null, UncategorisedRootId);

    private ITreeNode RootOf(ITreeNode node)
    {
        var current = node;
        while (current.ParentId is { } parent && Tree.Find(parent) is { } next)
        {
            current = next;
        }

        return current;
    }
}

using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>Loads and adds the nodes of either tree on the current context, so the tree operations are written once.</summary>
public static class TreeStore
{
    /// <summary>Every node of the family, tracked: the caller changes them and saves. The tenant filter limits the load to the current family.</summary>
    public static async Task<TreeIndex> LoadAsync(IAppDbContext db, TreeKind kind, CancellationToken cancellationToken)
    {
        IEnumerable<ITreeNode> nodes = kind == TreeKind.Category
            ? await db.Categories.ToListAsync(cancellationToken)
            : await db.Tags.ToListAsync(cancellationToken);

        return new TreeIndex(nodes);
    }

    public static void Add(IAppDbContext db, ITreeNode node)
    {
        switch (node)
        {
            case Category category:
                db.Categories.Add(category);
                break;
            case Tag tag:
                db.Tags.Add(tag);
                break;
            default:
                throw new ArgumentException("Not a node of a known tree.", nameof(node));
        }
    }

    public static bool IsProtected(ITreeNode node) => node is Category { Key: { } key } && Domain.Categories.ProtectedCategories.IsProtected(key);
}

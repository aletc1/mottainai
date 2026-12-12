using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Classification;

/// <summary>The edits of a tree that moving and merging share. They change tracked entities; the caller saves.</summary>
public static class TreeMutations
{
    /// <summary>
    /// Puts <paramref name="node"/>, with its descendants, under <paramref name="parent"/> (null: the top level): the paths of the whole subtree are rewritten, and a category takes the
    /// kind of its new tree (a top-level node keeps its own). The caller has checked cycles, names and depth. Returns how many nodes moved.
    /// </summary>
    public static int Reparent(TreeIndex index, ITreeNode node, ITreeNode? parent)
    {
        var subtree = index.Subtree(node.Id);
        var oldPath = node.Path;
        var newPath = parent is null ? TreePaths.Root(node.Id) : TreePaths.Child(parent.Path, node.Id);
        foreach (var member in subtree)
        {
            member.Path = newPath + member.Path[oldPath.Length..];
        }

        node.ParentId = parent?.Id;
        if (parent is Category newParent)
        {
            foreach (var category in subtree.OfType<Category>())
            {
                category.Kind = newParent.Kind;
            }
        }

        return subtree.Count;
    }
}

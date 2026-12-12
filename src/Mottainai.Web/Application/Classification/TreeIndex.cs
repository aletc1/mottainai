using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// A family's whole category or tag tree, held in memory (a few hundred nodes). Subtrees come from the materialised paths, so a query that filters by a node and its descendants is an
/// <c>ids.Contains(...)</c> over the set this gives: Application never sees the <c>ltree</c> type (docs/decisions/0011-ltree-hierarchies.md).
/// </summary>
public sealed class TreeIndex
{
    public const char Separator = '/';

    private readonly Dictionary<Guid, ITreeNode> _byId;
    private readonly ILookup<Guid?, ITreeNode> _children;

    public TreeIndex(IEnumerable<ITreeNode> nodes)
    {
        Nodes = [.. nodes];
        _byId = Nodes.ToDictionary(n => n.Id);
        _children = Nodes.ToLookup(n => n.ParentId);
    }

    public IReadOnlyList<ITreeNode> Nodes { get; }

    public ITreeNode? Find(Guid id) => _byId.GetValueOrDefault(id);

    public IEnumerable<ITreeNode> Roots => _children[null];

    public IEnumerable<ITreeNode> ChildrenOf(Guid? parentId) => _children[parentId];

    /// <summary>The node and every descendant, found by path prefix.</summary>
    public IReadOnlyList<ITreeNode> Subtree(Guid id)
    {
        if (!_byId.TryGetValue(id, out var root))
        {
            return [];
        }

        var prefix = root.Path + ".";
        return [.. Nodes.Where(n => n.Id == id || n.Path.StartsWith(prefix, StringComparison.Ordinal))];
    }

    public IReadOnlySet<Guid> SubtreeIds(Guid id) => Subtree(id).Select(n => n.Id).ToHashSet();

    /// <summary>True when <paramref name="candidate"/> is <paramref name="ancestor"/> itself or lies below it.</summary>
    public bool IsSelfOrDescendant(Guid candidate, Guid ancestor) =>
        _byId.TryGetValue(candidate, out var node) && _byId.TryGetValue(ancestor, out var top)
        && (node.Id == top.Id || node.Path.StartsWith(top.Path + ".", StringComparison.Ordinal));

    /// <summary>Levels from the root: 1 for a root.</summary>
    public static int Depth(ITreeNode node) => node.Path.Count(c => c == '.') + 1;

    /// <summary>The names from the root down, joined with <c>/</c>: "Housekeeping/Taxes".</summary>
    public string DisplayPath(Guid id)
    {
        var names = new List<string>();
        for (var node = Find(id); node is not null; node = node.ParentId is { } parent ? Find(parent) : null)
        {
            names.Add(node.Name);
        }

        names.Reverse();
        return string.Join(Separator, names);
    }

    /// <summary>Walks the names ("Housekeeping/Taxes"), ignoring case and surrounding spaces, and returns the node or null.</summary>
    public ITreeNode? Resolve(string path)
    {
        ITreeNode? current = null;
        foreach (var segment in SplitPath(path))
        {
            current = _children[current?.Id].FirstOrDefault(n => string.Equals(n.Name, segment, StringComparison.OrdinalIgnoreCase));
            if (current is null)
            {
                return null;
            }
        }

        return current;
    }

    public ITreeNode? ChildNamed(Guid? parentId, string name) =>
        _children[parentId].FirstOrDefault(n => string.Equals(n.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The node's own nature, or the closest ancestor's when it inherits (null). Only categories have one.</summary>
    public CategoryNature? EffectiveNature(Guid id)
    {
        for (var node = Find(id); node is not null; node = node.ParentId is { } parent ? Find(parent) : null)
        {
            if (node is Category { Nature: { } nature })
            {
                return nature;
            }
        }

        return null;
    }

    public static IReadOnlyList<string> SplitPath(string path) =>
        [.. path.Split(Separator).Select(s => s.Trim()).Where(s => s.Length > 0)];
}

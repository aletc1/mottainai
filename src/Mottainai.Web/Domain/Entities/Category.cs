using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Entities;

/// <summary>
/// A node of the tenant's category tree (N levels, docs/decisions/0011-ltree-hierarchies.md). A transaction has exactly one category, so totals never double count.
/// The nodes of the template are copied when the tenant is created; the family adds, renames, moves, merges and archives them.
/// </summary>
public sealed class Category : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public Guid? ParentId { get; set; }

    /// <summary>
    /// The materialised path, one label per ancestor and the node itself: the ids as hex without dashes, never the names (ltree labels
    /// cannot hold spaces or accents, and a rename must not rewrite anything). Mapped to <c>ltree</c> in Infrastructure; see <see cref="TreePaths"/>.
    /// </summary>
    public string Path { get; set; } = "";

    /// <summary>Stable identifier that rules and the MCC map refer to; it survives renaming. Only the nodes of the template have one.</summary>
    public string? Key { get; set; }

    public required string Name { get; set; }

    /// <summary>Always the kind of the root of its tree.</summary>
    public CategoryKind Kind { get; set; }

    /// <summary>Null means "inherit the parent's"; a root with null is a non-expense category.</summary>
    public CategoryNature? Nature { get; set; }

    public string? Icon { get; set; }

    public string? Color { get; set; }

    public int SortOrder { get; set; }

    /// <summary>False means archived: hidden from pickers and not offered to rules, but it keeps its history.</summary>
    public bool IsActive { get; set; } = true;
}

namespace Mottainai.Web.Domain.Entities;

/// <summary>A node of a tenant's category or tag tree: the part of both that the tree operations (create, rename, move, archive) share.</summary>
public interface ITreeNode : ITenantScoped
{
    Guid Id { get; }

    Guid? ParentId { get; set; }

    /// <summary>Ids of the ancestors and of the node, as hex without dashes, joined with dots.</summary>
    string Path { get; set; }

    string Name { get; set; }

    bool IsActive { get; set; }
}

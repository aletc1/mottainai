using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Entities;

/// <summary>A category of the tenant, copied from the template when the tenant is created. Two levels today (top-level and sub-category); S8 turns it into an N-level tree.</summary>
public sealed class Category : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public Guid? ParentId { get; set; }

    /// <summary>Stable identifier that rules and the MCC map refer to; it survives renaming.</summary>
    public required string Key { get; set; }

    public required string Name { get; set; }

    public CategoryKind Kind { get; set; }

    /// <summary>Null for the special non-expense categories.</summary>
    public CategoryNature? Nature { get; set; }

    public string? Icon { get; set; }

    public string? Color { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;
}

namespace Mottainai.Web.Domain.Entities;

/// <summary>
/// A node of the tenant's tag tree: same structure as <see cref="Category"/>, but a transaction can carry several tags, so the totals of two tags can overlap and the
/// application says so (docs/classification.md).
/// </summary>
public sealed class Tag : ITenantScoped, ITimestamped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public Guid? ParentId { get; set; }

    /// <summary>The materialised path of ids, as in <see cref="Category.Path"/>.</summary>
    public string Path { get; set; } = "";

    public required string Name { get; set; }

    public string? Color { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

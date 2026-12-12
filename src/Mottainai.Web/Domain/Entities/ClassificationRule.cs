namespace Mottainai.Web.Domain.Entities;

/// <summary>
/// A classification rule (docs/classification.md). <c>Conditions</c> and <c>Actions</c> are the JSON documents of the rule language; a rule is never deleted, only disabled
/// (<see cref="IsActive"/>), and every saved version is kept in <see cref="ClassificationRuleVersion"/>.
/// </summary>
public sealed class ClassificationRule : ITenantScoped, ITimestamped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public string Name { get; set; } = "";

    /// <summary>Lower runs first. Rules a person writes default to 100; the seed rules are 1000 and up.</summary>
    public int Priority { get; set; }

    public required string Conditions { get; set; }

    public required string Actions { get; set; }

    /// <summary>A rule that came with the application (a seed rule); the family may edit or disable it.</summary>
    public bool IsSystem { get; set; }

    /// <summary>Enabled. Disabling a rule does not touch the movements it already classified.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Starts at 1 and grows with every edit.</summary>
    public int Version { get; set; } = 1;

    /// <summary>Which seed rule this is, so the installer never adds it twice.</summary>
    public string? SeedKey { get; set; }

    /// <summary>No foreign key on purpose, like the audit log: a removed member leaves the trail.</summary>
    public Guid? CreatedByUserId { get; set; }

    public Guid? UpdatedByUserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

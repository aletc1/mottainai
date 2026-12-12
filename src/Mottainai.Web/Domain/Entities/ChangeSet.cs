using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Entities;

/// <summary>
/// A bulk change to classifications that is proposed, applied and can be undone (docs/decisions/0013-change-sets.md). The MCP server of S9 uses the same lifecycle for
/// every write. <c>Summary</c> and <c>Skipped</c> are JSON documents with ids, counts and totals: never a description or a counterparty.
/// </summary>
public sealed class ChangeSet : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public ChangeSetStatus Status { get; set; }

    public ChangeOrigin Origin { get; set; }

    public ChangeSetKind Kind { get; set; }

    /// <summary>No foreign key on purpose, like the audit log. Null for the system.</summary>
    public Guid? AuthorUserId { get; set; }

    public Guid? RuleId { get; set; }

    public int? RuleVersion { get; set; }

    /// <summary>The sync run whose movements a <see cref="ChangeSetKind.PostSync"/> set classified.</summary>
    public Guid? SyncRunId { get; set; }

    public required string Summary { get; set; }

    /// <summary>Movements the set holds.</summary>
    public int ItemCount { get; set; }

    /// <summary>Movements skipped when applying or undoing, with a code each.</summary>
    public string? Skipped { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Only a draft expires.</summary>
    public DateTimeOffset? ExpiresAt { get; set; }

    public DateTimeOffset? AppliedAt { get; set; }

    public Guid? AppliedByUserId { get; set; }

    public DateTimeOffset? UndoneAt { get; set; }

    public Guid? UndoneByUserId { get; set; }
}

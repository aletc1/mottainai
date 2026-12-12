using System.Text.Json;

namespace Mottainai.Web.Application.Commands.ChangeSets;

/// <summary>
/// A change set as the screens and the MCP show it. <c>Summary</c> is the diff (counts and totals per node); <c>Skipped</c> lists the movements that were skipped when applying or undoing
/// because they changed in the meantime, with a code each (the movements themselves are in the items).
/// </summary>
public sealed record ChangeSetDto(
    Guid Id,
    string Status,
    string Origin,
    string Kind,
    Guid? AuthorUserId,
    Guid? RuleId,
    int? RuleVersion,
    Guid? SyncRunId,
    int ItemCount,
    int SkippedCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset? AppliedAt,
    DateTimeOffset? UndoneAt,
    JsonElement Summary,
    IReadOnlyList<SkippedItemDto> Skipped);

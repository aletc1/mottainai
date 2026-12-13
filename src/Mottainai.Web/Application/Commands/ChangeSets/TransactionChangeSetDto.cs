namespace Mottainai.Web.Application.Commands.ChangeSets;

/// <summary>A change set that touched one movement, and what happened to that movement in it (<c>Outcome</c>: Pending, Applied, Skipped, Undone, UndoSkipped). Ids, kinds and states only.</summary>
public sealed record TransactionChangeSetDto(Guid ChangeSetId, string Kind, string Status, string Origin, string Outcome, DateTimeOffset CreatedAt, DateTimeOffset? AppliedAt, Guid? RuleId);

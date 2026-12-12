using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// What a change would do, computed without writing anything. <c>Matched</c> counts the movements a rule's conditions match (all of them, even those it would not change), by currency;
/// <c>LockedMatched</c> those among them that a person locked, which a rule never changes.
/// </summary>
public sealed class ChangePlan(ChangeSetKind kind, ClassificationRuntime runtime)
{
    public ChangeSetKind Kind { get; } = kind;

    public ClassificationRuntime Runtime { get; } = runtime;

    public Guid? RuleId { get; init; }

    public int? RuleVersion { get; init; }

    public Guid? SyncRunId { get; init; }

    public List<PlannedChange> Items { get; } = [];

    public int Scanned { get; set; }

    public int Matched { get; set; }

    public int LockedMatched { get; set; }

    public Dictionary<string, (int Count, decimal Total)> MatchedByCurrency { get; } = [];
}

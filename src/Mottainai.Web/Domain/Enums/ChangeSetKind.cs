namespace Mottainai.Web.Domain.Enums;

/// <summary>What a change set was made for.</summary>
public enum ChangeSetKind
{
    /// <summary>One rule applied to the history.</summary>
    RuleApply,

    /// <summary>Every enabled rule re-evaluated over the history.</summary>
    RulesApplyAll,

    /// <summary>A bulk reclassification chosen by a person, by ids or by filter.</summary>
    Reclassify,

    /// <summary>A single change made by hand in the explorer.</summary>
    Manual,

    /// <summary>What the rules did to the movements of one sync run.</summary>
    PostSync,

    /// <summary>A category merged into another: its movements, tags and rules move to the target.</summary>
    Merge,
}

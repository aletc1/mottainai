namespace Mottainai.Web.Domain.Enums;

/// <summary>What happened to one transaction of a change set.</summary>
public enum ItemOutcome
{
    Pending,
    Applied,

    /// <summary>Applying skipped it: the transaction no longer matched the "before" of the draft.</summary>
    Skipped,

    Undone,

    /// <summary>Undoing skipped it: someone changed the transaction after the set was applied.</summary>
    UndoSkipped,
}

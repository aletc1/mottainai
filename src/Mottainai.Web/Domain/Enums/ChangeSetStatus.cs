namespace Mottainai.Web.Domain.Enums;

/// <summary>Where a change set is in its life (docs/decisions/0013-change-sets.md). Stored as text: values are only appended.</summary>
public enum ChangeSetStatus
{
    /// <summary>Proposed and shown, nothing written to the transactions yet; it expires after 15 minutes.</summary>
    Draft,

    Applied,

    Undone,

    /// <summary>A draft nobody applied in time.</summary>
    Expired,
}

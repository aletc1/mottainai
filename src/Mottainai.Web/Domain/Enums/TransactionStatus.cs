namespace Mottainai.Web.Domain.Enums;

/// <summary>Booked or pending at the bank, or what a pending movement became (docs/decisions/0001-transaction-deduplication.md, amended by 0008). Stored as text: values are only appended.</summary>
public enum TransactionStatus
{
    Booked,
    Pending,

    /// <summary>A pending movement that a booked one replaced (it keeps a link to it for audit); never counted (docs/decisions/0008-pending-booked-reconciliation.md).</summary>
    Superseded,

    /// <summary>A pending movement the bank stopped returning and that never booked; kept, never counted.</summary>
    Cancelled,
}

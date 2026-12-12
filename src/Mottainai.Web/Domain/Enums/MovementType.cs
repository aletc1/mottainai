namespace Mottainai.Web.Domain.Enums;

/// <summary>What a transaction is for the family's accounts. Internal transfers are neither income nor expense.</summary>
public enum MovementType
{
    Unknown,
    Income,
    Expense,
    InternalTransfer,
    Refund,
    Saving,
    DebtPayment,
}

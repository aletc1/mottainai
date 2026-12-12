namespace Mottainai.Web.Domain.Enums;

/// <summary>Booked or pending at the bank; pending rows are a replaceable set (docs/decisions/0001-transaction-deduplication.md).</summary>
public enum TransactionStatus
{
    Booked,
    Pending,
}

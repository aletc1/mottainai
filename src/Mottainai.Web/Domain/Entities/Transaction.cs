using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Domain.Entities;

/// <summary>
/// A movement of one account. <c>Amount</c> is signed (credits positive). Deduplication: <c>EntryReference</c> when the bank gives one,
/// otherwise <c>ContentHash</c> + <c>Occurrence</c> (docs/decisions/0001-transaction-deduplication.md).
/// </summary>
public sealed class Transaction : ITenantScoped, ITimestamped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public Guid BankAccountId { get; set; }

    public TransactionSource Source { get; set; }

    public string? EntryReference { get; set; }

    public required string ContentHash { get; set; }

    /// <summary>0 for the first row with this hash on the account, 1 for the next identical one, and so on.</summary>
    public short Occurrence { get; set; }

    public TransactionStatus Status { get; set; }

    /// <summary>Booking date, else value date, else transaction date: the mapper applies the fallback.</summary>
    public DateOnly BookingDate { get; set; }

    public DateOnly? ValueDate { get; set; }

    public Money Amount { get; set; }

    public string? CounterpartyName { get; set; }

    /// <summary>Filled at ingest, because <c>Raw</c> only keeps masked IBANs. Counterparty IBANs were absent in the sandbox: unverified.</summary>
    public IbanHash? CounterpartyIbanHash { get; set; }

    public string? Description { get; set; }

    /// <summary>A hint: only some transactions carry it.</summary>
    public string? Mcc { get; set; }

    public string? BankTxCode { get; set; }

    public string? BankTxSubCode { get; set; }

    /// <summary>The bank payload as JSON, with every IBAN masked (<c>RawPayloadSanitizer</c>).</summary>
    public required string Raw { get; set; }

    public MovementType MovementType { get; set; }

    public Guid? CategoryId { get; set; }

    /// <summary>No table yet: merchants arrive in M2.</summary>
    public Guid? MerchantId { get; set; }

    public ClassificationSource? ClassificationSource { get; set; }

    /// <summary>The rule that set the category, when <c>ClassificationSource</c> is <c>Rule</c>.</summary>
    public Guid? RuleId { get; set; }

    /// <summary>A person chose the category or the movement type: rules never overwrite them (docs/decisions/0012-classification-precedence.md).</summary>
    public bool ManualLocked { get; set; }

    /// <summary>The change set that last changed the classification, for provenance and for undo.</summary>
    public Guid? ChangeSetId { get; set; }

    public Guid? TransferPairId { get; set; }

    /// <summary>A bank charge that pays a card's bill: it is in no total, the card's purchases are (docs/credit-cards.md).</summary>
    public Guid? CardAccountId { get; set; }

    /// <summary>For a <c>Superseded</c> pending row: the booked row that replaced it (docs/decisions/0008-pending-booked-reconciliation.md).</summary>
    public Guid? SupersededById { get; set; }

    /// <summary>
    /// When the bank first stopped returning this row. A pending row stays so flagged until it books elsewhere or is cancelled; a booked row stays flagged for review and is never deleted. Cleared when the bank returns it again.
    /// </summary>
    public DateTimeOffset? MissingFromSourceAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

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

    public Guid? TransferPairId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

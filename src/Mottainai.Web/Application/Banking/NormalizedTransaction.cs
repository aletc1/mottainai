using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Application.Banking;

/// <summary>
/// A bank transaction in the internal model. No field holds a clear IBAN: only the masked form and the keyed hash. <paramref name="RawJson"/> is the item
/// exactly as received (it does carry IBANs, names and amounts): keep it in memory only and pass it through <see cref="RawPayloadSanitizer"/> before it is stored.
/// </summary>
public sealed record NormalizedTransaction(
    string RawJson,
    string ProviderStatus,
    TransactionStatus Status,
    Money Amount,
    DateOnly BookingDate,
    BookingDateSource BookingDateSource,
    DateOnly? ValueDate,
    DateOnly? TransactionDate,
    string? CounterpartyName,
    MaskedIban? CounterpartyIbanMasked,
    IbanHash? CounterpartyIbanHash,
    string? Description,
    string? Mcc,
    string? BankTxCode,
    string? BankTxSubCode,
    string? BankTxDescription,
    string? EntryReference,
    string? TransactionId)
{
    // Financial data: a record prints every member by default.
    public override string ToString() => nameof(NormalizedTransaction);
}

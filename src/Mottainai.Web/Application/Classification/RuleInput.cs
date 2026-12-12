using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Application.Classification;

/// <summary>The columns of a movement that conditions look at, with the texts already normalised once (not once per rule).</summary>
public sealed class RuleInput
{
    public required Guid Id { get; init; }

    public required Guid AccountId { get; init; }

    public required DateOnly BookingDate { get; init; }

    public required decimal Amount { get; init; }

    public required string Currency { get; init; }

    public required MovementType MovementType { get; init; }

    public IbanHash? CounterpartyIbanHash { get; init; }

    public string? Mcc { get; init; }

    public string NormalizedDescription { get; init; } = "";

    public string NormalizedCounterparty { get; init; } = "";

    public string NormalizedBankTxCode { get; init; } = "";

    public string NormalizedBankTxSubCode { get; init; } = "";

    public static RuleInput From(Transaction t) =>
        new()
        {
            Id = t.Id,
            AccountId = t.BankAccountId,
            BookingDate = t.BookingDate,
            Amount = t.Amount.Amount,
            Currency = t.Amount.Currency.Code,
            MovementType = t.MovementType,
            CounterpartyIbanHash = t.CounterpartyIbanHash,
            Mcc = t.Mcc,
            NormalizedDescription = TextNormalizer.Normalize(t.Description),
            NormalizedCounterparty = TextNormalizer.Normalize(t.CounterpartyName),
            NormalizedBankTxCode = TextNormalizer.Normalize(t.BankTxCode),
            NormalizedBankTxSubCode = TextNormalizer.Normalize(t.BankTxSubCode),
        };
}

using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Application.Banking;

/// <summary>An account in the internal model. <paramref name="RawJson"/> holds the full IBAN: see <see cref="NormalizedTransaction"/>.</summary>
public sealed record NormalizedAccount(
    string Uid,
    string? IdentificationHash,
    string? CashAccountType,
    string? Currency,
    string? Name,
    string? Product,
    string? Details,
    string? Usage,
    MaskedIban? IbanMasked,
    IbanHash? IbanHash,
    string RawJson)
{
    public override string ToString() => nameof(NormalizedAccount);
}

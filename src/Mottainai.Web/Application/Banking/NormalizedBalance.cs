using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Application.Banking;

/// <summary>A balance as the bank reports it: the amount is not re-signed and the type is free text (ITBD, ITAV, OTHR, CLBD, ...).</summary>
public sealed record NormalizedBalance(
    string BalanceType,
    Money Amount,
    DateOnly? ReferenceDate,
    DateTimeOffset? LastChangeDateTime,
    string? Name,
    string RawJson)
{
    public override string ToString() => nameof(NormalizedBalance);
}

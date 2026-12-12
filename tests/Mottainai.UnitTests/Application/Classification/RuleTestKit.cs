using Mottainai.Web.Application.Classification;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.UnitTests.Application.Classification;

/// <summary>Builds movements and evaluates conditions given as JSON, so the tests read like the rules they check.</summary>
internal static class RuleTestKit
{
    public static readonly Guid Account = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public static RuleInput Row(
        decimal amount = -10m,
        string? description = null,
        string? counterparty = null,
        string? mcc = null,
        string? code = null,
        string? subCode = null,
        DateOnly? date = null,
        MovementType type = MovementType.Expense,
        IbanHash? iban = null,
        Guid? account = null,
        string currency = "EUR") =>
        new()
        {
            Id = Guid.NewGuid(),
            AccountId = account ?? Account,
            BookingDate = date ?? new DateOnly(2026, 3, 15),
            Amount = amount,
            Currency = currency,
            MovementType = type,
            CounterpartyIbanHash = iban,
            Mcc = mcc,
            NormalizedDescription = TextNormalizer.Normalize(description),
            NormalizedCounterparty = TextNormalizer.Normalize(counterparty),
            NormalizedBankTxCode = TextNormalizer.Normalize(code),
            NormalizedBankTxSubCode = TextNormalizer.Normalize(subCode),
        };

    public static IbanHash Hash(byte seed) => new(Enumerable.Repeat(seed, IbanHash.Length).ToArray());

    public static string HashJson(IbanHash hash) => $$"""{"hash":"{{Convert.ToBase64String(hash.AsSpan())}}","masked":"ES91 **** **** **** 1332"}""";

    public static RulePredicate Compile(string conditions)
    {
        var parsed = RuleParser.ParseConditions(conditions);
        parsed.Errors.ShouldBeEmpty();

        return parsed.Predicate!;
    }

    /// <summary>One condition inside <c>all</c>.</summary>
    public static string One(string field, string op, string? valueJson = null) =>
        valueJson is null
            ? $$"""{"all":[{"field":"{{field}}","op":"{{op}}"}]}"""
            : $$"""{"all":[{"field":"{{field}}","op":"{{op}}","value":{{valueJson}}}]}""";

    public static bool Matches(string conditions, RuleInput row, ClassificationContext? context = null) => Compile(conditions)(row, context ?? new ClassificationContext());

    public static IReadOnlyList<RuleError> Errors(string conditions) => RuleParser.ParseConditions(conditions).Errors;
}

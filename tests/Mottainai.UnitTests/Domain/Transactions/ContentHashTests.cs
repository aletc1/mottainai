using Mottainai.Web.Domain.Transactions;

namespace Mottainai.UnitTests.Domain.Transactions;

public class ContentHashTests
{
    private static string Hash(string? description = "Cafe Central", decimal amount = -2.50m, DateOnly? date = null, string currency = "EUR") =>
        ContentHash.Compute(date ?? new DateOnly(2026, 12, 1), amount, currency, description, "BAR PEPE", "CardPayment", "POS");

    [Fact]
    public void Compute_IsDeterministic()
    {
        Hash().ShouldBe(Hash());
        Hash().Length.ShouldBe(64);
    }

    [Fact]
    public void Compute_IgnoresCaseDiacriticsAndWhitespaceInText()
    {
        Hash("  café   central ").ShouldBe(Hash("CAFE CENTRAL"));
    }

    [Fact]
    public void Compute_ChangesWithDateAmountCurrencyOrText()
    {
        var baseline = Hash();
        Hash(date: new DateOnly(2026, 12, 2)).ShouldNotBe(baseline);
        Hash(amount: -2.51m).ShouldNotBe(baseline);
        Hash(currency: "DKK").ShouldNotBe(baseline);
        Hash("Cafe Norte").ShouldNotBe(baseline);
    }

    [Fact]
    public void Compute_DoesNotConfuseDifferentSplitsOfTheFields_WhenATextContainsTheSeparator()
    {
        var one = ContentHash.Compute(new DateOnly(2026, 12, 1), -1m, "EUR", "A|B", "C", null, null);
        var other = ContentHash.Compute(new DateOnly(2026, 12, 1), -1m, "EUR", "A", "B|C", null, null);

        one.ShouldNotBe(other);
    }

    [Fact]
    public void Compute_TreatsNullAndEmptyTextTheSame()
    {
        Hash(null).ShouldBe(Hash(""));
    }
}

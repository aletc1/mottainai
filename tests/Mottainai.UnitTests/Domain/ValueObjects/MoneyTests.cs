using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.UnitTests.Domain.ValueObjects;

public class MoneyTests
{
    private static readonly Currency Eur = Currency.Of("EUR");

    [Theory]
    [InlineData("0.01")]
    [InlineData("-1234.50")]
    [InlineData("9999999999999999.99")]
    public void Constructor_WithTwoDecimalsOrLess_KeepsTheExactAmount(string text)
    {
        var amount = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        new Money(amount, Eur).Amount.ShouldBe(amount);
    }

    [Fact]
    public void Constructor_WithMoreThanTwoDecimals_Throws()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new Money(0.001m, Eur));
    }

    [Fact]
    public void Constructor_BeyondNumeric18_2_Throws()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new Money(10_000_000_000_000_000m, Eur));
    }

    [Fact]
    public void Add_WithDifferentCurrencies_Throws()
    {
        Should.Throw<InvalidOperationException>(() => new Money(1m, Eur) + new Money(1m, Currency.Of("DKK")));
    }

    [Fact]
    public void Add_IsExactWhereFloatingPointIsNot()
    {
        (new Money(0.10m, Eur) + new Money(0.20m, Eur)).Amount.ShouldBe(0.30m);
    }

    [Theory]
    [InlineData("eur")]
    [InlineData("EURO")]
    [InlineData("E1R")]
    public void Currency_Of_RejectsAnythingButThreeUpperCaseLetters(string code)
    {
        Should.Throw<ArgumentException>(() => Currency.Of(code));
    }
}

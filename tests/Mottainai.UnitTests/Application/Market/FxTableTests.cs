using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.UnitTests.Application.Market;

public class FxTableTests
{
    private static FxTable Table() => new(
    [
        new FxRate { RateDate = new DateOnly(2026, 1, 5), Currency = "USD", EurRate = 2m, Source = "t" },
        new FxRate { RateDate = new DateOnly(2026, 1, 8), Currency = "USD", EurRate = 4m, Source = "t" },
    ]);

    [Theory]
    [InlineData(2026, 1, 5, 2)]
    [InlineData(2026, 1, 7, 2)] // a day without a rate uses the one before
    [InlineData(2026, 1, 8, 4)]
    [InlineData(2026, 3, 1, 4)]
    public void ARateIsTheLastOneOnOrBeforeTheDay(int year, int month, int day, int expected) =>
        Table().RateOn("USD", new DateOnly(year, month, day)).ShouldBe(expected);

    [Fact]
    public void BeforeTheFirstRate_ThereIsNone() => Table().RateOn("USD", new DateOnly(2026, 1, 4)).ShouldBeNull();

    [Fact]
    public void Euro_IsAlwaysOne() => Table().RateOn("eur", new DateOnly(1990, 1, 1)).ShouldBe(1m);

    [Fact]
    public void Conversion_GoesThroughTheEuro_AtTheDaysRates()
    {
        var table = Table();

        table.Convert(10m, "EUR", "USD", new DateOnly(2026, 1, 6)).ShouldBe(20m);
        table.Convert(40m, "USD", "EUR", new DateOnly(2026, 1, 9)).ShouldBe(10m);
        table.Convert(10m, "EUR", "EUR", new DateOnly(1990, 1, 1)).ShouldBe(10m);
        table.Convert(10m, "EUR", "GBP", new DateOnly(2026, 1, 9)).ShouldBeNull();
    }

    [Theory]
    [InlineData("DE000A1EWWW0", true)]
    [InlineData("cash-trade-republic", true)]
    [InlineData("bitcoin", true)]
    [InlineData("DE000A1EWWW", false)]
    [InlineData("a", false)]
    [InlineData("../etc/passwd", false)]
    [InlineData("Bitcoin", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void AKeyIsAnIsinOrASeedKey(string? key, bool valid) => MarketKeys.IsValid(key).ShouldBe(valid);

    [Fact]
    public void ASeedKeyThatIsTooLong_IsRefused() => MarketKeys.IsValid("a" + new string('b', 41)).ShouldBeFalse();
}

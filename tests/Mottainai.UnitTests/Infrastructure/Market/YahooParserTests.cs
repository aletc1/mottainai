using Mottainai.Web.Application.Market;
using Mottainai.Web.Infrastructure.Market.Sources;

namespace Mottainai.UnitTests.Infrastructure.Market;

public class YahooParserTests
{
    [Fact]
    public void History_ReadsBarsAdjustedCloseAndDividends_AndSkipsRowsWithoutAClose()
    {
        using var document = MarketFixtures.Json("yahoo", "chart-daily.json");

        var history = YahooParser.ParseHistory("ACME.MC", document);

        history.Currency.ShouldBe("EUR");
        history.Exchange.ShouldBe("Madrid");
        history.Bars.Count.ShouldBe(4); // the third bar has a null close
        history.Bars[0].ShouldBe(new DailyBar(new DateOnly(2026, 1, 5), 10.0m, 10.2m, 9.9m, 10.1m, 9.9m, 1000));
        history.Bars[^1].Date.ShouldBe(new DateOnly(2026, 1, 9));
        history.Bars[^1].AdjClose.ShouldBe(10.5m);
        history.Dividends.ShouldBe([new DividendEvent(new DateOnly(2026, 1, 7), 0.25m)]);
    }

    [Fact]
    public void History_UnknownSymbol_IsNotFound()
    {
        using var document = MarketFixtures.Json("yahoo", "chart-error.json");

        Should.Throw<MarketSourceException>(() => YahooParser.ParseHistory("NOPE", document)).Code.ShouldBe("not-found");
    }

    [Fact]
    public void History_ThatIsNotDaily_IsRefused_BecauseCoarserBarsWouldCorruptEveryMetric()
    {
        using var document = MarketFixtures.Json("yahoo", "chart-degraded.json");

        Should.Throw<MarketSourceException>(() => YahooParser.ParseHistory("ACME.MC", document)).Code.ShouldBe("schema-changed");
    }

    [Fact]
    public void History_AnotherShape_IsSchemaChanged()
    {
        using var document = System.Text.Json.JsonDocument.Parse("""{"something":"else"}""");

        Should.Throw<MarketSourceException>(() => YahooParser.ParseHistory("X", document)).Code.ShouldBe("schema-changed");
    }

    [Fact]
    public void Intraday_KeepsOnlyMinutesWithAPrice()
    {
        using var document = MarketFixtures.Json("yahoo", "chart-intraday.json");

        var series = YahooParser.ParseIntraday("ACME.MC", document);

        series.Bars.Count.ShouldBe(2);
        series.Bars[0].Close.ShouldBe(10.41m);
        series.Bars[1].Volume.ShouldBe(600);
    }

    [Fact]
    public void Quotes_ReadAllFields_AndIgnoreEntriesWithoutAPrice()
    {
        using var document = MarketFixtures.Json("yahoo", "quote.json");

        var quote = YahooParser.ParseQuotes(document).ShouldHaveSingleItem();

        quote.Symbol.ShouldBe("ACME.MC");
        quote.Price.ShouldBe(10.5m);
        quote.Change.ShouldBe(-0.2m);
        quote.DayLow.ShouldBe(10.3m);
        quote.High52Week.ShouldBe(11.9m);
        quote.PreviousClose.ShouldBe(10.7m);
        quote.Volume.ShouldBe(123456);
        quote.Exchange.ShouldBe("Madrid");
    }

    [Fact]
    public void DividendStats_ReadRateYieldPayoutAndNextExDate()
    {
        using var document = MarketFixtures.Json("yahoo", "quote-summary.json");

        var stats = YahooParser.ParseDividendStats(document).ShouldNotBeNull();

        stats.AnnualRate.ShouldBe(0.5m);
        stats.Yield.ShouldBe(0.0476m);
        stats.PayoutRatio.ShouldBe(0.6m);
        stats.NextExDate.ShouldBe(new DateOnly(2026, 7, 1));
    }

    [Fact]
    public void DividendStats_ZeroRates_MeanNoDividends()
    {
        using var document = MarketFixtures.Json("yahoo", "quote-summary-none.json");

        YahooParser.ParseDividendStats(document).ShouldBeNull();
    }
}

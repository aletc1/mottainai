using System.Text.Json;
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

    [Fact]
    public void LondonLines_QuotedInPence_AreStoredAsPounds()
    {
        const string chart = """{"chart":{"result":[{"meta":{"currency":"GBp","dataGranularity":"1d","gmtoffset":0},"timestamp":[1767571200],"indicators":{"quote":[{"open":[1200.0],"high":[1250.0],"low":[1190.0],"close":[1234.5],"volume":[10]}],"adjclose":[{"adjclose":[1234.5]}]},"events":{"dividends":{"1":{"amount":25.0,"date":1767571200}}}}],"error":null}}""";
        const string quote = """{"quoteResponse":{"result":[{"symbol":"ACME.L","regularMarketPrice":1234.5,"regularMarketChange":10.0,"regularMarketChangePercent":0.8,"currency":"GBp"}]}}""";

        using var chartDocument = JsonDocument.Parse(chart);
        using var quoteDocument = JsonDocument.Parse(quote);
        var history = YahooParser.ParseHistory("ACME.L", chartDocument);
        var snapshot = YahooParser.ParseQuotes(quoteDocument).Single();

        history.Currency.ShouldBe("GBP");
        history.Bars.Single().Close.ShouldBe(12.345m);
        history.Dividends.Single().Amount.ShouldBe(0.25m);
        snapshot.Currency.ShouldBe("GBP");
        snapshot.Price.ShouldBe(12.345m);
        snapshot.Change.ShouldBe(0.1m);
        snapshot.ChangePercent.ShouldBe(0.8m);
    }

    [Theory]
    [InlineData("ZAc", "ZAR")]
    [InlineData("ILA", "ILS")]
    public void JohannesburgAndTelAvivLines_QuotedInTheMinorUnit_AreStoredInTheMajorUnit_WithTheCapInTheSameCurrency(string quoted, string major)
    {
        // The price is 1,200 cents; Yahoo gives the cap in the major unit (1 million shares x 12 = 12 million).
        var quote = """{"quoteResponse":{"result":[{"symbol":"ACME.JO","regularMarketPrice":1200.0,"currency":"QUOTED","marketCap":12000000,"sharesOutstanding":1000000}]}}""".Replace("QUOTED", quoted, StringComparison.Ordinal);

        using var document = JsonDocument.Parse(quote);
        var snapshot = YahooParser.ParseQuotes(document).Single();

        snapshot.Currency.ShouldBe(major); // so the cap has an ECB rate to be converted with
        snapshot.Price.ShouldBe(12m);
        snapshot.MarketCap.ShouldBe(12_000_000m);
    }

    [Fact]
    public void DividendRate_QuotedInPence_IsStoredInPounds_AndTheYieldIsUntouched()
    {
        const string summary = """{"quoteSummary":{"result":[{"summaryDetail":{"currency":"GBp","dividendRate":{"raw":25.0},"dividendYield":{"raw":0.02}},"calendarEvents":{}}],"error":null}}""";

        using var document = JsonDocument.Parse(summary);
        var stats = YahooParser.ParseDividendStats(document).ShouldNotBeNull();

        stats.AnnualRate.ShouldBe(0.25m);
        stats.Yield.ShouldBe(0.02m);
    }
}

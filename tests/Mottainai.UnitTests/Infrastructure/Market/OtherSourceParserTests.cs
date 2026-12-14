using Mottainai.Web.Application.Market;
using Mottainai.Web.Infrastructure.Market;
using Mottainai.Web.Infrastructure.Market.Sources;

namespace Mottainai.UnitTests.Infrastructure.Market;

public class OtherSourceParserTests
{
    [Fact]
    public void Finnhub_ReadsTheProfile_AndAnEmptyObjectIsUnknown()
    {
        using var known = MarketFixtures.Json("finnhub", "profile.json");
        using var unknown = MarketFixtures.Json("finnhub", "profile-unknown.json");

        var profile = FinnhubProfileSource.Parse(known).ShouldNotBeNull();
        profile.Industry.ShouldBe("Utilities");
        profile.Country.ShouldBe("ES");
        profile.LogoUrl.ShouldBe("https://logos.example.test/acme.png");
        FinnhubProfileSource.Parse(unknown).ShouldBeNull();
    }

    [Fact]
    public void Fmp_ReadsTheProfile_AndAnErrorObjectIsTheLimit()
    {
        using var known = MarketFixtures.Json("fmp", "profile.json");
        using var limit = MarketFixtures.Json("fmp", "limit.json");

        var profile = FmpProfileSource.Parse(known).ShouldNotBeNull();
        profile.Sector.ShouldBe("Utilities");
        Should.Throw<MarketSourceException>(() => FmpProfileSource.Parse(limit)).Code.ShouldBe("rate-limited");
    }

    [Fact]
    public void Wikipedia_FindsTheEntity_ItsPagesAndTheSummary()
    {
        using var search = MarketFixtures.Json("wikipedia", "search.json");
        using var sitelinks = MarketFixtures.Json("wikipedia", "sitelinks.json");
        using var summary = MarketFixtures.Json("wikipedia", "summary.json");

        var id = WikipediaDescriptionSource.ParseSearch(search).ShouldNotBeNull();
        var titles = WikipediaDescriptionSource.ParseSitelinks(sitelinks, id);
        var description = WikipediaDescriptionSource.ParseSummary(summary, "es", id).ShouldNotBeNull();

        id.ShouldBe("Q900001");
        titles["es"].ShouldBe("Acme Energía");
        titles["en"].ShouldBe("Acme Energy");
        description.Language.ShouldBe("es");
        description.Text.ShouldStartWith("Acme Energía");
        description.SourceUrl.ShouldContain("es.wikipedia.org");
    }

    [Fact]
    public void Ecb_ReadsEveryDayAndCurrency_OldestFirst()
    {
        var days = EcbFxRateSource.Parse(MarketFixtures.Text("ecb", "daily.xml"));

        days.Select(d => d.Date).ShouldBe([new DateOnly(2026, 1, 8), new DateOnly(2026, 1, 9)]);
        days[1].PerEur["USD"].ShouldBe(1.2m);
        days[1].PerEur["GBP"].ShouldBe(0.85m);
    }

    [Fact]
    public void Ecb_NotXml_IsSchemaChanged() =>
        Should.Throw<MarketSourceException>(() => EcbFxRateSource.Parse("<html>")).Code.ShouldBe("schema-changed");

    [Fact]
    public void OpenFigi_GivesOneListPerIsin_EmptyWhenUnknown()
    {
        using var document = MarketFixtures.Json("openfigi", "mapping.json");

        var results = OpenFigiSymbolResolver.Parse(document);

        results.Count.ShouldBe(2);
        results[0].Select(l => l.ExchCode).ShouldBe(["SM", "GY"]);
        results[0][0].Ticker.ShouldBe("ACM");
        results[1].ShouldBeEmpty();
    }

    [Fact]
    public void Xetra_FindsTheHeaderRow_AndSkipsRowsWithoutAMnemonic()
    {
        var instruments = XetraInstrumentSource.Parse(MarketFixtures.Text("xetra", "instruments.csv"));

        instruments.Count.ShouldBe(2);
        instruments[0].ShouldBe(new XetraInstrument("XX0000000001", "ACM", "ACME ENERGIA SA", "EUR", "CS"));
        instruments[1].Mnemonic.ShouldBe("SWLD");
    }

    [Fact]
    public void Frankfurt_KeepsActiveStocksAndEtps_ReadsTheHomeMarket_AndSkipsBondsFundsAndLeavingRows()
    {
        var instruments = FrankfurtInstrumentSource.Parse(MarketFixtures.Text("frankfurt", "instruments.csv"));

        instruments.ShouldBe(
        [
            new XetraInstrument("XX0000000001", "ACM", "ACME ENERGIA SA", "EUR", "CS", "XMAD"),
            new XetraInstrument("XX0000000011", "TTK", "TOKYO TABACO KK", "EUR", "CS", "XTKS"),
            new XetraInstrument("XX0000000002", "SWLD", "SAMPLE WORLD UCITS ETF", "EUR", "ETF", "XFRA"),
        ]);
    }

    [Fact]
    public async Task Frankfurt_StreamedLineByLine_GivesTheSameRowsAsTheString()
    {
        using var reader = new StringReader(MarketFixtures.Text("frankfurt", "instruments.csv"));

        var streamed = await TradableInstrumentsCsv.ParseAsync(reader, MarketSources.Frankfurt, TestContext.Current.CancellationToken);

        streamed.ShouldBe(FrankfurtInstrumentSource.Parse(MarketFixtures.Text("frankfurt", "instruments.csv")));
    }

    [Fact]
    public void Frankfurt_NoHeader_IsSchemaChangedOfItsOwnSource() =>
        Should.Throw<MarketSourceException>(() => FrankfurtInstrumentSource.Parse("Market:;XFRA\nnothing;useful")).ShouldSatisfyAllConditions(e => e.Code.ShouldBe("schema-changed"), e => e.SourceName.ShouldBe("frankfurt"));

    [Fact]
    public void Xetra_NoHeader_IsSchemaChanged() =>
        Should.Throw<MarketSourceException>(() => XetraInstrumentSource.Parse("nothing;useful")).Code.ShouldBe("schema-changed");
}

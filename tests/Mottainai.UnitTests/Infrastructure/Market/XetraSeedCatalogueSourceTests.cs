using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market.Catalogue;

namespace Mottainai.UnitTests.Infrastructure.Market;

public class XetraSeedCatalogueSourceTests
{
    private static readonly MarketSeed Seed = new(
        [new SeedInstrument("oro", "Oro", "Commodity", "GC=F", "Materias primas", null, "USD", null, "Q897", null), new SeedInstrument("cuenta", "Cuenta remunerada", "Cash", null, null, null, "EUR", null, null, "texto")],
        [new SeedOrderItem("cuenta", null), new SeedOrderItem("XX0000000002", "Acme Pretty"), new SeedOrderItem("oro", null), new SeedOrderItem("XX9999999999", "Not Listed")]);

    private static readonly XetraInstrument[] Xetra =
    [
        new("XX0000000001", "ACM", "ACME ENERGIA SA", "EUR", "CS"),
        new("XX0000000002", "SWLD", "ISHARES SAMPLE WORLD UCITS ETF", "EUR", "ETF"),
        new("XX0000000003", "BOND", "SOME BOND", "EUR", "BOND"),
        new("XX0000000001", "ACM", "ACME ENERGIA SA (DUPLICATE ROW)", "EUR", "CS"),
    ];

    private static IReadOnlyList<CatalogueEntry> Build() => XetraSeedCatalogueSource.Build(Xetra, Seed);

    [Fact]
    public void OnlyStocksAndExchangeTradedProducts_AreTaken_Once()
    {
        Build().Where(e => e.RawType != "Seed").Select(e => e.Key).ShouldBe(["XX0000000001", "XX0000000002"]);
    }

    [Fact]
    public void AStock_GetsItsCountryAsSubtitle_AndAnEtpItsIssuer()
    {
        var stock = Build().Single(e => e.Key == "XX0000000001");
        var etp = Build().Single(e => e.Key == "XX0000000002");

        stock.Subtitle.ShouldBeNull(); // "XX" is no country: unknown is nothing, not a guess
        stock.Country.ShouldBeNull();
        etp.Subtitle.ShouldBe("iShares");
        etp.Country.ShouldBeNull();
        etp.DisplayTicker.ShouldBe("SWLD");
        etp.RawType.ShouldBe("ETF");
    }

    [Fact]
    public void TheCuratedOrder_RanksListedInstruments_UsesThePrettyName_AndNeverCreatesAnUnlistedOne()
    {
        var entries = Build();

        entries.Single(e => e.Key == "XX0000000002").PopularityRank.ShouldBe(2);
        entries.Single(e => e.Key == "XX0000000002").Name.ShouldBe("Acme Pretty");
        entries.Single(e => e.Key == "XX0000000001").PopularityRank.ShouldBeNull();
        entries.ShouldNotContain(e => e.Key == "XX9999999999");
    }

    [Fact]
    public void SeedInstruments_AreAddedWithTheirClassSymbolAndRank()
    {
        var gold = Build().Single(e => e.Key == "oro");

        gold.SeedClass.ShouldBe(AssetClass.Commodity);
        gold.YahooSymbol.ShouldBe("GC=F");
        gold.WikidataId.ShouldBe("Q897");
        gold.PopularityRank.ShouldBe(3);
        gold.Isin.ShouldBeNull();
        Build().Single(e => e.Key == "cuenta").Description.ShouldBe("texto");
    }
}

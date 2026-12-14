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

    private static readonly XetraInstrument[] Frankfurt =
    [
        new("XX0000000001", "ACM", "ACME ENERGIA SA (FRANKFURT ROW)", "EUR", "CS", "XMAD"),
        new("XX0000000021", "TTK", "TOKYO TABACO KK", "EUR", "CS", "XTKS"),
        new("XX0000000022", "SPX", "SPACE EXPL.TECHS. CL.A", "EUR", "CS", "XNGS"),
        new("XX0000000023", "BND", "SOME BOND", "EUR", "BOND", "XFRA"),
    ];

    private static readonly MarketSeed NamedSeed = Seed with
    {
        Names = [new SeedName("XX0000000022", "SpaceX", ["Space Exploration Technologies", "Space X"]), new SeedName("XX0000000001", null, ["Alfa"]), new SeedName("XX8888888888", "Not Listed")],
    };

    private static IReadOnlyList<CatalogueEntry> BuildWithFrankfurt() => XetraSeedCatalogueSource.Build(Xetra, Frankfurt, NamedSeed);

    [Fact]
    public void WhatOnlyFrankfurtLists_IsAdded_WithoutACurrency_AndAnIsinBothListKeepsTheXetraRow()
    {
        var entries = BuildWithFrankfurt();

        entries.Where(e => e.RawType != "Seed").Select(e => e.Key).ShouldBe(["XX0000000001", "XX0000000002", "XX0000000021", "XX0000000022"]);
        var tokyo = entries.Single(e => e.Key == "XX0000000021");
        tokyo.Currency.ShouldBeNull(); // Frankfurt's EUR is its trading currency, not the stock's
        tokyo.DisplayTicker.ShouldBe("TTK");
        tokyo.PopularityRank.ShouldBeNull();
        var both = entries.Single(e => e.Key == "XX0000000001");
        both.Name.ShouldBe("ACME ENERGIA SA");
        both.Currency.ShouldBe("EUR");
    }

    [Fact]
    public void TheHomeMarket_ComesFromFrankfurtsRow_EvenWhenXetrasRowWinsTheInstrument_AndOnlyForStocks()
    {
        var entries = BuildWithFrankfurt();

        entries.Single(e => e.Key == "XX0000000001").HomeMic.ShouldBe("XMAD"); // Xetra's row wins; Frankfurt's primary market is kept
        entries.Single(e => e.Key == "XX0000000021").HomeMic.ShouldBe("XTKS");
        entries.Single(e => e.Key == "XX0000000002").HomeMic.ShouldBeNull(); // an ETF has no home market to rank by
    }

    [Fact]
    public void ASeedName_RenamesWithoutRanking_AndKeepsTheExchangeNameAndTheAliasesForSearch()
    {
        var entries = BuildWithFrankfurt();

        var spaceX = entries.Single(e => e.Key == "XX0000000022");
        spaceX.Name.ShouldBe("SpaceX");
        spaceX.PopularityRank.ShouldBeNull();
        spaceX.Aliases.ShouldBe(["Space Exploration Technologies", "Space X", "SPACE EXPL.TECHS. CL.A"]);
        entries.Single(e => e.Key == "XX0000000001").Aliases.ShouldBe(["Alfa"]); // no new name: the exchange name stays the name
        entries.ShouldNotContain(e => e.Key == "XX8888888888");
        entries.Single(e => e.Key == "XX0000000002").Aliases.ShouldBe(["ISHARES SAMPLE WORLD UCITS ETF"]); // the curated order's name replaces the exchange's too
    }

    private static IReadOnlyList<CatalogueEntry> Build() => XetraSeedCatalogueSource.Build(Xetra, [], Seed);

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

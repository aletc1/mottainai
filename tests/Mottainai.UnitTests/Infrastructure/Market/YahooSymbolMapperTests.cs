using Mottainai.Web.Application.Market;

namespace Mottainai.UnitTests.Infrastructure.Market;

public class YahooSymbolMapperTests
{
    [Theory]
    [InlineData("ACM", "SM", "ACM.MC")]
    [InlineData("ACM", "GY", "ACM.DE")]
    [InlineData("TEST", "US", "TEST")]
    [InlineData("BRK/B", "UN", "BRK-B")]
    [InlineData("2914", "JT", "2914.T")]
    [InlineData("700", "HK", "0700.HK")]
    [InlineData("9988", "HK", "9988.HK")]
    [InlineData("BHP", "AT", "BHP.AX")]
    [InlineData("SHOP", "CT", "SHOP.TO")]
    [InlineData("005930", "KS", "005930.KS")]
    [InlineData("ACM", "ZZ", null)]
    [InlineData(null, "SM", null)]
    public void ToYahoo_AppliesTheExchangeSuffix(string? ticker, string? exch, string? expected) =>
        YahooSymbolMapper.ToYahoo(ticker, exch).ShouldBe(expected);

    [Theory]
    [InlineData("ES0000000001", "SM")]
    [InlineData("DE0000000001", "GY")]
    [InlineData("IE0000000001", "GY")]
    [InlineData("US0000000001", "US")]
    [InlineData("JP3726800000", "JT")]
    [InlineData("HK0000000001", "HK")]
    [InlineData("AU000000BHP4", "AT")]
    [InlineData("CA0000000001", "CT")]
    public void HomeExchange_FollowsTheIsinPrefix(string isin, string expected) => YahooSymbolMapper.HomeExchange(isin).ShouldBe(expected);

    [Theory]
    [InlineData("ACM", "SF", "ACM.ST")]
    [InlineData("ACM", "FF", "ACM.HE")]
    [InlineData("ACM", "DF", "ACM.CO")]
    [InlineData("ACM", "CV", "ACM.V")]
    [InlineData("ACM", "KQ", "ACM.KQ")]
    public void ToYahoo_KnowsTheGrowthSegmentsOfTheHomeMarketTable(string ticker, string exch, string expected) => YahooSymbolMapper.ToYahoo(ticker, exch).ShouldBe(expected);

    [Fact]
    public void EveryExchangeCodeOfTheHomeMarketTable_HasAYahooSuffix()
    {
        foreach (var market in HomeMarkets.Defaults().Values)
        {
            foreach (var code in market.ExchCodes)
            {
                YahooSymbolMapper.ToYahoo("TEST", code).ShouldNotBeNull($"{market.Mic}: exchange code {code} has no Yahoo suffix");
            }
        }
    }

    [Fact]
    public void WithAHomeMarket_ItsOwnListingWinsOverTheIsinCountrys_AndAGrowthSegmentCounts()
    {
        FigiListing[] listings =
        [
            new("1", null, "ACME", "GY", null, null),
            new("2", null, "ACMEB", "SF", null, null),
            new("3", null, "ACME", "SS", null, null),
        ];
        var firstNorth = HomeMarkets.Defaults()["XSTO"];

        // The ISIN says Sweden (SS); the market Frankfurt states is Stockholm with its First North code too: either is home, ahead of the German line.
        YahooSymbolMapper.Candidates(listings, "SE0000000001", firstNorth).Take(2).ShouldBe(["ACMEB.ST", "ACME.ST"], ignoreOrder: true);
        YahooSymbolMapper.Candidates(listings, "SE0000000001", firstNorth)[2].ShouldBe("ACME.DE");
        // A Cayman company listed in Hong Kong is priced there, not on its German line.
        FigiListing[] cayman = [new("1", null, "TCT", "GY", null, null), new("2", null, "700", "HK", null, null)];
        YahooSymbolMapper.Pick(cayman, "KY0000000001", HomeMarkets.Defaults()["XHKG"])!.Figi.ShouldBe("2");
    }

    [Fact]
    public void Pick_PrefersTheHomeMarket_ThenXetra_AndIgnoresUnmappedExchanges()
    {
        FigiListing[] listings =
        [
            new("1", null, "ACM", "ZZ", null, null),
            new("2", null, "ACM", "GY", null, null),
            new("3", null, "ACM", "SM", null, null),
        ];

        YahooSymbolMapper.Pick(listings, "ES0000000001")!.Figi.ShouldBe("3");
        YahooSymbolMapper.Pick(listings, "IE0000000001")!.Figi.ShouldBe("2");
        YahooSymbolMapper.Pick([listings[0]], "ES0000000001").ShouldBeNull();
    }

    [Fact]
    public void ATokyoStock_IsPricedOnItsHomeMarketBeforeTheGermanCompositeLine()
    {
        FigiListing[] listings =
        [
            new("1", null, "JAT", "GR", null, null),
            new("2", null, "2914", "JT", null, null),
            new("3", null, "JAT", "AV", null, null),
        ];

        YahooSymbolMapper.Candidates(listings, "JP3726800000").ShouldBe(["2914.T", "JAT.DE", "JAT.VI"]);
    }

    [Fact]
    public void Candidates_AreOrderedHomeMarketThenXetraThenTheRest_WithoutRepeats()
    {
        FigiListing[] listings =
        [
            new("1", null, "ACM", "LN", null, null),
            new("2", null, "ACM", "GY", null, null),
            new("3", null, "ACM", "SM", null, null),
            new("4", null, "ACM", "GR", null, null),
            new("5", null, "ACM", "ZZ", null, null),
        ];

        YahooSymbolMapper.Candidates(listings, "ES0000000001").ShouldBe(["ACM.MC", "ACM.DE", "ACM.L"]);
        YahooSymbolMapper.Candidates(listings, "IE0000000001").ShouldBe(["ACM.DE", "ACM.L", "ACM.MC"]);
        YahooSymbolMapper.Candidates([listings[4]], "ES0000000001").ShouldBeEmpty();
    }
}

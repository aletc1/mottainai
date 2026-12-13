using Mottainai.Web.Application.Market;

namespace Mottainai.UnitTests.Infrastructure.Market;

public class YahooSymbolMapperTests
{
    [Theory]
    [InlineData("ACM", "SM", "ACM.MC")]
    [InlineData("ACM", "GY", "ACM.DE")]
    [InlineData("TEST", "US", "TEST")]
    [InlineData("BRK/B", "UN", "BRK-B")]
    [InlineData("ACM", "ZZ", null)]
    [InlineData(null, "SM", null)]
    public void ToYahoo_AppliesTheExchangeSuffix(string? ticker, string? exch, string? expected) =>
        YahooSymbolMapper.ToYahoo(ticker, exch).ShouldBe(expected);

    [Theory]
    [InlineData("ES0000000001", "SM")]
    [InlineData("DE0000000001", "GY")]
    [InlineData("IE0000000001", "GY")]
    [InlineData("US0000000001", "US")]
    public void HomeExchange_FollowsTheIsinPrefix(string isin, string expected) => YahooSymbolMapper.HomeExchange(isin).ShouldBe(expected);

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

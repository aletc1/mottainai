using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market;

namespace Mottainai.UnitTests.Application.Market;

public class HomeMarketsTests
{
    [Theory]
    [InlineData("XNYS", HomeRegion.US)]
    [InlineData("XNAS", HomeRegion.US)]
    [InlineData("PINL", HomeRegion.US)]
    [InlineData("XETR", HomeRegion.Europe)]
    [InlineData("XLON", HomeRegion.Europe)]
    [InlineData("XSWX", HomeRegion.Europe)]
    [InlineData("AIMX", HomeRegion.Europe)]
    [InlineData("XTKS", HomeRegion.Japan)]
    [InlineData("XHKG", HomeRegion.AsiaPacific)]
    [InlineData("XASX", HomeRegion.AsiaPacific)]
    [InlineData("XTSE", HomeRegion.Canada)]
    [InlineData("XTSX", HomeRegion.Canada)]
    [InlineData("XJSE", HomeRegion.Other)]
    public void TheRegionFollowsTheHomeMarket(string mic, HomeRegion expected) => HomeMarkets.RegionOf(mic, HomeMarkets.Defaults()).ShouldBe(expected);

    [Fact]
    public void AMarketTheTableDoesNotKnow_IsOther_AndNoMarketAtAllHasNoRegion()
    {
        HomeMarkets.RegionOf("ZZZZ", HomeMarkets.Defaults()).ShouldBe(HomeRegion.Other);
        HomeMarkets.RegionOf(null, HomeMarkets.Defaults()).ShouldBeNull();
        HomeMarkets.RegionOf("  ", HomeMarkets.Defaults()).ShouldBeNull();
    }

    [Fact]
    public void TheRegionComesFromTheHomeMarket_NotFromTheIsin()
    {
        // A Cayman company (ISIN KY) listed in Hong Kong is Asia-Pacific; a Bermuda one on Nasdaq is US.
        HomeMarkets.MicFromIsin("KY0000000001").ShouldBeNull();
        HomeMarkets.RegionOf("XHKG", HomeMarkets.Defaults()).ShouldBe(HomeRegion.AsiaPacific);
        HomeMarkets.RegionOf("XNGS", HomeMarkets.Defaults()).ShouldBe(HomeRegion.US);
    }

    [Theory]
    [InlineData("JP3726800000", "XTKS")]
    [InlineData("us0378331005", "XNYS")]
    [InlineData("GB00B10RZP78", "XLON")]
    [InlineData("KY0000000001", null)]
    [InlineData(null, null)]
    public void WithNoFrankfurtRow_TheIsinsCountryIsTheLastResort(string? isin, string? expected) => HomeMarkets.MicFromIsin(isin).ShouldBe(expected);

    [Fact]
    public void AConfiguredRow_ReplacesWhatItSets_AndAddsAMarketTheDefaultsDoNotKnow()
    {
        var options = new MarketOptions();
        options.HomeMarketOverrides["XTKS"] = new HomeMarketOptions { Region = HomeRegion.AsiaPacific };
        options.HomeMarketOverrides["XJPX"] = new HomeMarketOptions { Region = HomeRegion.Japan, ExchCodes = ["JT"], Suffix = ".T" };

        var table = options.HomeMarketTable();

        table["XTKS"].Region.ShouldBe(HomeRegion.AsiaPacific);
        table["XTKS"].Suffix.ShouldBe(".T"); // not set: the default stays
        table["XJPX"].Region.ShouldBe(HomeRegion.Japan);
        HomeMarkets.Defaults()["XTKS"].Region.ShouldBe(HomeRegion.Japan); // the defaults are never mutated
    }

    [Theory]
    [InlineData("Common Stock", true, false)]
    [InlineData("REIT", true, false)]
    [InlineData(null, true, false)]
    [InlineData("ADR", false, true)]
    [InlineData("GDR", false, true)]
    [InlineData("Singapore DR", false, true)]
    [InlineData("Canadian DR", false, true)]
    [InlineData("CDI", false, true)]
    [InlineData("Dutch Cert", false, true)]
    [InlineData("Closed-End Fund", false, false)]
    [InlineData("Preference", false, false)]
    public void OnlyAnOrdinaryShareIsACompanyToRank(string? securityType, bool ordinary, bool receipt)
    {
        SecurityKinds.IsOrdinaryShare(securityType).ShouldBe(ordinary);
        SecurityKinds.IsDepositaryReceipt(securityType).ShouldBe(receipt);
    }
}

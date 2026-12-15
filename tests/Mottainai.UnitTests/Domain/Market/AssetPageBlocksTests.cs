using Mottainai.Web.Domain.Market;

namespace Mottainai.UnitTests.Domain.Market;

public class AssetPageBlocksTests
{
    [Theory]
    [InlineData(AssetClass.Stock, true)]
    [InlineData(AssetClass.Etp, true)]
    [InlineData(AssetClass.Crypto, false)]
    [InlineData(AssetClass.Index, false)]
    [InlineData(AssetClass.Commodity, false)]
    [InlineData(AssetClass.Cash, false)]
    public void Dividends_OnlyForStocksAndEtps(AssetClass assetClass, bool shown) => AssetPageBlocks.For(assetClass).Contains(PageBlock.Dividends).ShouldBe(shown);

    [Fact]
    public void Cash_HasNoPrice_OnlyAboutAnalysisAndCatalogue()
    {
        AssetPageBlocks.For(AssetClass.Cash).ShouldBe([PageBlock.About, PageBlock.Analysis, PageBlock.Catalogue]);
        AssetPageBlocks.HasPrice(AssetClass.Cash).ShouldBeFalse();
    }

    [Theory]
    [InlineData(AssetClass.Stock)]
    [InlineData(AssetClass.Etp)]
    [InlineData(AssetClass.Crypto)]
    [InlineData(AssetClass.Index)]
    [InlineData(AssetClass.Commodity)]
    public void EveryPricedClass_ShowsPriceChartRiskAndSimulator(AssetClass assetClass)
    {
        var blocks = AssetPageBlocks.For(assetClass);

        blocks.ShouldContain(PageBlock.Chart);
        blocks.ShouldContain(PageBlock.Quote);
        blocks.ShouldContain(PageBlock.Risk);
        blocks.ShouldContain(PageBlock.Simulator);
    }

    [Fact]
    public void OnlyAnIndexCannotBeBought()
    {
        AssetPageBlocks.CannotBeBought(AssetClass.Index).ShouldBeTrue();
        AssetPageBlocks.CannotBeBought(AssetClass.Commodity).ShouldBeFalse();
    }

    [Theory]
    [InlineData(AssetClass.Stock)]
    [InlineData(AssetClass.Etp)]
    [InlineData(AssetClass.Crypto)]
    [InlineData(AssetClass.Index)]
    [InlineData(AssetClass.Commodity)]
    [InlineData(AssetClass.Cash)]
    [InlineData(AssetClass.Other)]
    public void EveryClass_ShowsTheFamilysAnalysis_RightAfterAbout(AssetClass assetClass)
    {
        var blocks = AssetPageBlocks.For(assetClass).ToList();

        blocks.IndexOf(PageBlock.Analysis).ShouldBe(blocks.IndexOf(PageBlock.About) + 1);
    }

    [Theory]
    [InlineData(AssetClass.Stock, true)]
    [InlineData(AssetClass.Etp, false)]
    [InlineData(AssetClass.Crypto, false)]
    [InlineData(AssetClass.Index, false)]
    [InlineData(AssetClass.Commodity, false)]
    [InlineData(AssetClass.Cash, false)]
    [InlineData(AssetClass.Other, false)]
    public void TheWarningChecksAndTheFunnel_AreOnlyForStocks_RightAfterTheSimulator(AssetClass assetClass, bool shown)
    {
        var blocks = AssetPageBlocks.For(assetClass).ToList();

        blocks.Contains(PageBlock.Checks).ShouldBe(shown);
        blocks.Contains(PageBlock.Funnel).ShouldBe(shown);
        if (shown)
        {
            blocks.IndexOf(PageBlock.Checks).ShouldBe(blocks.IndexOf(PageBlock.Simulator) + 1);
            blocks.IndexOf(PageBlock.Funnel).ShouldBe(blocks.IndexOf(PageBlock.Checks) + 1);
        }
    }

    [Theory]
    [InlineData(AssetClass.Stock)]
    [InlineData(AssetClass.Etp)]
    [InlineData(AssetClass.Crypto)]
    [InlineData(AssetClass.Index)]
    [InlineData(AssetClass.Commodity)]
    public void EveryPricedClass_OpensWithThePriceHistory_AndTheSimulatorRightBelow(AssetClass assetClass)
    {
        var blocks = AssetPageBlocks.For(assetClass);

        blocks[0].ShouldBe(PageBlock.Chart);
        blocks[1].ShouldBe(PageBlock.Simulator);
    }
}

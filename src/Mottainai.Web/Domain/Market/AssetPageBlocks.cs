namespace Mottainai.Web.Domain.Market;

/// <summary>Which blocks of the asset page each asset class shows (every class shows the family's analysis, INV-2). The API returns this list, so the page and the end-to-end tests share one source of truth.</summary>
public static class AssetPageBlocks
{
    // Every priced class opens with the price history and, right below it, the simulator: that is what a person looks for first.
    private static readonly PageBlock[] Priced = [PageBlock.Chart, PageBlock.Simulator, PageBlock.Quote, PageBlock.Risk, PageBlock.KeyData, PageBlock.About, PageBlock.Analysis, PageBlock.Catalogue];

    public static IReadOnlyList<PageBlock> For(AssetClass assetClass) => assetClass switch
    {
        // Stocks and ETPs: dividends too; a stock also has its warning checks and its place in the weekly funnel (the page puts these two in a side column, in this order, after the simulator on a phone) and its annual accounts (an accumulating ETF says so instead of showing figures).
        AssetClass.Stock => [PageBlock.Chart, PageBlock.Simulator, PageBlock.Checks, PageBlock.Funnel, PageBlock.Quote, PageBlock.Risk, PageBlock.Dividends, PageBlock.KeyData, PageBlock.AnnualAccounts, PageBlock.About, PageBlock.Analysis, PageBlock.Catalogue],
        AssetClass.Etp => [PageBlock.Chart, PageBlock.Simulator, PageBlock.Quote, PageBlock.Risk, PageBlock.Dividends, PageBlock.KeyData, PageBlock.About, PageBlock.Analysis, PageBlock.Catalogue],
        AssetClass.Crypto or AssetClass.Index or AssetClass.Commodity => Priced,
        // The remunerated account has a rate and conditions, no price.
        AssetClass.Cash => [PageBlock.About, PageBlock.Analysis, PageBlock.Catalogue],
        _ => [PageBlock.About, PageBlock.Analysis, PageBlock.Catalogue],
    };

    /// <summary>An index has a price and a history but cannot be bought: the page says so next to its simulator.</summary>
    public static bool CannotBeBought(AssetClass assetClass) => assetClass == AssetClass.Index;

    /// <summary>Whether the instrument has a price at all (and so a quote, a chart and a history).</summary>
    public static bool HasPrice(AssetClass assetClass) => For(assetClass).Contains(PageBlock.Chart);
}

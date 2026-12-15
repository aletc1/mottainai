namespace Mottainai.Web.Application.Market.Checks;

/// <summary>The nine criteria of the initial screen, in the order the page shows them. The SPA dictionaries have exactly these keys (a test).</summary>
public static class ScreenKeys
{
    public const string MarketCap = "market-cap";
    public const string RevenueCagr = "revenue-cagr";
    public const string EpsCagr = "eps-cagr";
    public const string Roic = "roic";
    public const string Roe = "roe";
    public const string NetMargin = "net-margin";
    public const string NetDebtEbitda = "net-debt-ebitda";
    public const string FcfPositive = "fcf-positive";
    public const string PeBand = "pe-band";

    public static readonly IReadOnlyList<string> All = [MarketCap, RevenueCagr, EpsCagr, Roic, Roe, NetMargin, NetDebtEbitda, FcfPositive, PeBand];
}

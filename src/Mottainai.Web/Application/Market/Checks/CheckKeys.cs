namespace Mottainai.Web.Application.Market.Checks;

/// <summary>The stored keys of the checks, in the order they are shown. The SPA dictionaries and the English texts of the MCP answer have exactly these keys (a test).</summary>
public static class CheckKeys
{
    public const string PriceVsRange = "price-vs-range";
    public const string ImpliedReturn = "implied-return";
    public const string PeVsHistory = "pe-vs-history";
    public const string PeBand = "pe-band";
    public const string Peg = "peg";
    public const string PFcf = "p-fcf";
    public const string FcfYears = "fcf-years";
    public const string MarginTrend = "margin-trend";
    public const string QualityVsSector = "quality-vs-sector";
    public const string Roic = "roic";
    public const string RoicYears = "roic-years";
    public const string Roe = "roe";
    public const string NetMargin = "net-margin";
    public const string RevenueCagr = "revenue-cagr";
    public const string EpsCagr = "eps-cagr";
    public const string FcfPerShareCagr = "fcf-per-share-cagr";
    public const string SalesVsProfit = "sales-vs-profit";
    public const string NetDebtEbitda = "net-debt-ebitda";
    public const string InterestCoverage = "interest-coverage";
    public const string Dilution = "dilution";
    public const string Payout = "payout";
    public const string MaxDrawdown = "max-drawdown";
    public const string Volatility = "volatility";
    public const string Rise12M = "rise-12m";
    public const string Fall12M = "fall-12m";
    public const string ReportAge = "report-age";
    public const string PriceAge = "price-age";
    public const string Origin = "origin";

    public static readonly IReadOnlyList<string> All =
    [
        PriceVsRange, ImpliedReturn, PeVsHistory, PeBand, Peg, PFcf,
        FcfYears, MarginTrend, QualityVsSector, Roic, RoicYears, Roe, NetMargin,
        RevenueCagr, EpsCagr, FcfPerShareCagr, SalesVsProfit,
        NetDebtEbitda, InterestCoverage, Dilution, Payout,
        MaxDrawdown, Volatility, Rise12M, Fall12M, ReportAge, PriceAge, Origin,
    ];

    public static CheckQuestion QuestionOf(string key) => key switch
    {
        PriceVsRange or ImpliedReturn or PeVsHistory or PeBand or Peg or PFcf => CheckQuestion.Expensive,
        FcfYears or MarginTrend or QualityVsSector or Roic or RoicYears or Roe or NetMargin => CheckQuestion.Business,
        RevenueCagr or EpsCagr or FcfPerShareCagr or SalesVsProfit => CheckQuestion.Growth,
        NetDebtEbitda or InterestCoverage or Dilution or Payout => CheckQuestion.Debt,
        MaxDrawdown or Volatility or Rise12M or Fall12M => CheckQuestion.Risk,
        ReportAge or PriceAge or Origin => CheckQuestion.Data,
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown check."),
    };
}

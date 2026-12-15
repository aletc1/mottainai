namespace Mottainai.Web.Application.Market.Checks;

/// <summary>The stored keys of the checks, in the order they are shown. The SPA dictionaries and the English texts of the MCP answer have exactly these keys (a test).</summary>
public static class CheckKeys
{
    public const string PriceVsRange = "price-vs-range";
    public const string ImpliedReturn = "implied-return";
    public const string PeVsHistory = "pe-vs-history";
    public const string FcfYears = "fcf-years";
    public const string MarginTrend = "margin-trend";
    public const string QualityVsSector = "quality-vs-sector";
    public const string NetDebtEbitda = "net-debt-ebitda";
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
        PriceVsRange, ImpliedReturn, PeVsHistory, FcfYears, MarginTrend, QualityVsSector, NetDebtEbitda, Dilution, Payout, MaxDrawdown, Volatility, Rise12M, Fall12M, ReportAge, PriceAge, Origin,
    ];

    public static CheckQuestion QuestionOf(string key) => key switch
    {
        PriceVsRange or ImpliedReturn or PeVsHistory => CheckQuestion.Expensive,
        FcfYears or MarginTrend or QualityVsSector => CheckQuestion.Business,
        NetDebtEbitda or Dilution or Payout => CheckQuestion.Debt,
        MaxDrawdown or Volatility or Rise12M or Fall12M => CheckQuestion.Risk,
        ReportAge or PriceAge or Origin => CheckQuestion.Data,
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown check."),
    };
}

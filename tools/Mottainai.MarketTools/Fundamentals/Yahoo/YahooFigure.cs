namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>One figure of the INV-4 list and the name Yahoo's fundamentals time series gives it (<c>annual</c> or <c>trailing</c> + <c>Type</c>). <c>Core</c> figures decide the gate.</summary>
internal sealed record YahooFigure(string Name, string Type, bool Core = false)
{
    public static readonly IReadOnlyList<YahooFigure> All =
    [
        new("revenue", "TotalRevenue", true),
        new("grossProfit", "GrossProfit"),
        new("operatingIncome", "OperatingIncome", true),
        new("ebitda", "EBITDA"),
        new("depreciationAmortization", "ReconciledDepreciation"),
        new("netIncome", "NetIncome", true),
        new("epsDiluted", "DilutedEPS"),
        new("operatingCashFlow", "OperatingCashFlow", true),
        new("capex", "CapitalExpenditure", true),
        new("freeCashFlow", "FreeCashFlow"),
        new("totalDebt", "TotalDebt"),
        new("leaseObligations", "CapitalLeaseObligations"),
        new("cash", "CashAndCashEquivalents"),
        new("netDebt", "NetDebt"),
        new("dilutedShares", "DilutedAverageShares", true),
        new("sharesOutstanding", "OrdinarySharesNumber"),
        new("dividendsPaid", "CashDividendsPaid"),
        new("totalAssets", "TotalAssets", true),
        new("equity", "StockholdersEquity"),
        new("interestExpense", "InterestExpense"),
    ];

    /// <summary>Components of debt, only to see whether <c>TotalDebt</c> includes leases.</summary>
    public static readonly IReadOnlyList<YahooFigure> DebtParts =
    [
        new("longTermDebt", "LongTermDebt"),
        new("currentDebt", "CurrentDebt"),
        new("longTermLeases", "LongTermCapitalLeaseObligation"),
        new("currentLeases", "CurrentCapitalLeaseObligation"),
    ];

    public static IEnumerable<string> AnnualTypes(IEnumerable<YahooFigure> figures) => figures.Select(f => "annual" + f.Type);

    public static IEnumerable<string> TrailingTypes(IEnumerable<YahooFigure> figures) => figures.Select(f => "trailing" + f.Type);
}

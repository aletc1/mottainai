namespace Mottainai.Web.Application.Market;

/// <summary>
/// The names of the annual figures INV-4 keeps, one column each in <c>market_fundamental_years</c> (in the currency of the accounts, except the share counts and the per-share figure). A
/// source gives the ones it has: every figure is nullable and a missing one is "no data", never zero.
/// </summary>
public static class FundamentalFigures
{
    public const string Revenue = "revenue";
    public const string GrossProfit = "grossProfit";
    public const string OperatingIncome = "operatingIncome";
    public const string Ebitda = "ebitda";
    public const string DepreciationAmortization = "depreciationAmortization";
    public const string NetIncome = "netIncome";
    public const string EpsDiluted = "epsDiluted";
    public const string OperatingCashFlow = "operatingCashFlow";
    public const string Capex = "capex";
    public const string FreeCashFlow = "freeCashFlow";
    public const string TotalDebt = "totalDebt";
    public const string LeaseObligations = "leaseObligations";
    public const string Cash = "cash";
    public const string NetDebt = "netDebt";
    public const string DilutedShares = "dilutedShares";
    public const string SharesOutstanding = "sharesOutstanding";
    public const string DividendsPaid = "dividendsPaid";
    public const string TotalAssets = "totalAssets";
    public const string Equity = "equity";
    public const string InterestExpense = "interestExpense";
    public const string PretaxIncome = "pretaxIncome";
    public const string IncomeTaxExpense = "incomeTaxExpense";

    public static readonly IReadOnlyList<string> All =
    [
        Revenue, GrossProfit, OperatingIncome, Ebitda, DepreciationAmortization, NetIncome, EpsDiluted, OperatingCashFlow, Capex, FreeCashFlow,
        TotalDebt, LeaseObligations, Cash, NetDebt, DilutedShares, SharesOutstanding, DividendsPaid, TotalAssets, Equity, InterestExpense,
        PretaxIncome, IncomeTaxExpense,
    ];

    /// <summary>Decimal places each figure is stored with (the column's scale): the comparison of an old and a new value is made after rounding to it, so a value does not look "changed" only because of the database's rounding.</summary>
    public static int ScaleOf(string figure) => figure switch
    {
        EpsDiluted => 8,
        _ => 2,
    };

    /// <summary>A value beyond what <c>numeric(18,2)</c> holds is not stored (a source's unit error, not a company): the figure is missing.</summary>
    public const decimal MaxMagnitude = 9_999_999_999_999_999m;
}

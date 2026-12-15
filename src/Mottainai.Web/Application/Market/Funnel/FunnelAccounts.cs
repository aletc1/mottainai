using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// The figures the rules need from a year of accounts, with the way each is obtained when the source does not give it (INV-4 measured that Yahoo returns no revenue, EBITDA, diluted EPS or diluted
/// share count). Every figure says how it was obtained, and a missing one is null, never zero.
/// </summary>
public static class FunnelAccounts
{
    public const string Reported = "reported";

    public static decimal? Fcf(MarketFundamentalYear y) =>
        y.FreeCashFlow ?? (y.OperatingCashFlow is { } operating && y.Capex is { } capex ? operating - Math.Abs(capex) : null);

    public static (decimal? Value, string? Basis) Ebitda(MarketFundamentalYear y) =>
        y.Ebitda is { } reported ? (reported, Reported) : y.OperatingIncome is { } income && y.DepreciationAmortization is { } depreciation ? (income + Math.Abs(depreciation), "operating-income-plus-depreciation") : (null, null);

    public static (decimal? Value, string? Basis) NetDebt(MarketFundamentalYear y) =>
        y.TotalDebt is { } debt && y.Cash is { } cash ? (debt - cash, "total-debt-minus-cash") : y.NetDebt is { } reported ? (reported, Reported) : (null, null);

    public static (decimal? Value, string? Basis) Shares(MarketFundamentalYear y) =>
        y.DilutedShares is > 0 and var diluted ? (diluted, "diluted") : y.SharesOutstanding is > 0 and var outstanding ? (outstanding, "outstanding") : (null, null);

    /// <summary>Earnings per share: the reported diluted figure, else net income over the year's share count (which is not the diluted figure, and says so).</summary>
    public static (decimal? Value, string? Basis) Eps(MarketFundamentalYear y)
    {
        if (y.EpsDiluted is { } reported)
        {
            return (reported, Reported);
        }

        return y.NetIncome is { } income && Shares(y) is { Value: { } shares, Basis: { } basis } ? (income / shares, "net-income-per-share-" + basis) : (null, null);
    }

    /// <summary>Two years' share counts on the same basis (both diluted, or both outstanding), or null when they have no common one: mixing the two would read a definition change as dilution.</summary>
    public static (decimal Latest, decimal Earlier, string Basis)? SharePair(MarketFundamentalYear latest, MarketFundamentalYear earlier)
    {
        if (latest.DilutedShares is > 0 and var l1 && earlier.DilutedShares is > 0 and var e1)
        {
            return (l1, e1, "diluted");
        }

        return latest.SharesOutstanding is > 0 and var l2 && earlier.SharesOutstanding is > 0 and var e2 ? (l2, e2, "outstanding") : null;
    }

    /// <summary>Net debt, EBITDA and their ratio for one year, with how each was obtained. The ratio is null unless net debt is known and EBITDA is positive. Shared by the funnel's filter and by the checks.</summary>
    public sealed record LeverageFigures(decimal? NetDebt, string? NetDebtBasis, decimal? Ebitda, string? EbitdaBasis, decimal? Ratio);

    public static LeverageFigures Leverage(MarketFundamentalYear y)
    {
        var (netDebt, netDebtBasis) = NetDebt(y);
        var (ebitda, ebitdaBasis) = Ebitda(y);
        decimal? ratio = netDebt is { } debt && ebitda is > 0 and var positive ? Math.Round(debt / positive, 6, MidpointRounding.AwayFromZero) : null;

        return new LeverageFigures(netDebt, netDebtBasis, ebitda, ebitdaBasis, ratio);
    }

    /// <summary>The yearly growth of the share count from <paramref name="years"/> back to <paramref name="latest"/>, on a basis both years share; null when the earlier year or a common basis is missing.</summary>
    public static (decimal Growth, string Basis)? ShareGrowth(IReadOnlyList<MarketFundamentalYear> years, MarketFundamentalYear latest, int yearsBack)
    {
        var earlier = years.FirstOrDefault(y => y.FiscalYear == latest.FiscalYear - yearsBack);
        if (earlier is null || SharePair(latest, earlier) is not { } pair || DecimalMath.Root(pair.Latest / pair.Earlier, yearsBack) is not { } root)
        {
            return null;
        }

        return (Math.Round(root - 1m, 6, MidpointRounding.AwayFromZero), pair.Basis);
    }

    /// <summary>The free cash flow of the last <paramref name="size"/> years (oldest first, null where unknown) and how many are known and positive.</summary>
    public static (IReadOnlyList<decimal?> Values, int Known, int Positive) FcfWindow(IReadOnlyList<MarketFundamentalYear> years, int size)
    {
        var values = years.TakeLast(size).Select(Fcf).ToList();

        return (values, values.Count(v => v is not null), values.Count(v => v > 0));
    }

    /// <summary>One row per fiscal year (the first, as the caller gives them in order of preference), oldest first, and only the years in the currency of the latest one: a company that changed its reporting currency is compared in the new one.</summary>
    public static List<MarketFundamentalYear> Normalise(IReadOnlyList<MarketFundamentalYear> years)
    {
        var perYear = years.Where(y => y.SupersededAt is null).GroupBy(y => y.FiscalYear).Select(g => g.First()).OrderBy(y => y.FiscalYear).ToList();
        if (perYear.Count == 0)
        {
            return perYear;
        }

        var currency = perYear[^1].Currency;

        return perYear.Where(y => string.Equals(y.Currency, currency, StringComparison.OrdinalIgnoreCase)).ToList();
    }
}

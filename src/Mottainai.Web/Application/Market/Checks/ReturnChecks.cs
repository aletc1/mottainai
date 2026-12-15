using System.Globalization;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Checks;

/// <summary>
/// The returns the business earns (INV-7b): the return on invested capital of the latest year and over several years, the return on equity, the net margin, and how many times operating profit covers the interest. Pure functions of the
/// normalised accounts. A figure that cannot be worked out is <c>NoData</c> with a reason, never zero; a tax rate that is assumed rather than measured is labelled so.
/// </summary>
public static class ReturnChecks
{
    public sealed record RoicYear(int FiscalYear, decimal Value, decimal TaxRate, string TaxBasis);

    /// <summary>
    /// The return on invested capital of <c>years[index]</c>: operating income after tax over invested capital (equity plus net debt, the average of the opening and the closing year when the opening one exists and is positive). The tax rate is the
    /// year's own (income tax over pre-tax income, between 0 and 50 %) when both are stated, else <see cref="CheckParameters.NotionalTaxRate"/>. A year with a loss pays no tax. Returns the reason when it cannot be worked out.
    /// </summary>
    public static (RoicYear? Year, string? Reason) Roic(IReadOnlyList<MarketFundamentalYear> years, int index, CheckParameters p)
    {
        var y = years[index];
        if (y.OperatingIncome is not { } income)
        {
            return (null, "no-operating-income");
        }

        if (y.Equity is not { } equity)
        {
            return (null, "no-equity");
        }

        if (FunnelAccounts.NetDebt(y).Value is not { } netDebt)
        {
            return (null, "no-net-debt");
        }

        var capital = equity + netDebt;
        if (capital <= 0)
        {
            return (null, "invested-capital-not-positive");
        }

        if (index > 0 && years[index - 1] is { } before && before.FiscalYear == y.FiscalYear - 1 && before.Equity is { } openingEquity && FunnelAccounts.NetDebt(before).Value is { } openingDebt && openingEquity + openingDebt > 0)
        {
            capital = (capital + openingEquity + openingDebt) / 2m;
        }

        var (rate, basis) = y.PretaxIncome is > 0 and var pretax && y.IncomeTaxExpense is >= 0 and var tax
            ? (Math.Clamp(tax / pretax, 0m, 0.5m), "effective")
            : (p.NotionalTaxRate, "notional");
        var nopat = income > 0 ? income * (1m - rate) : income;

        return (new RoicYear(y.FiscalYear, Math.Round(nopat / capital, 6, MidpointRounding.AwayFromZero), Math.Round(rate, 6, MidpointRounding.AwayFromZero), basis), null);
    }

    public static CheckResult RoicLatest(List<MarketFundamentalYear> years, CheckParameters p)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.Roic, "no-accounts");
        }

        var (year, reason) = Roic(years, years.Count - 1, p);
        if (year is null)
        {
            return CheckResult.NoData(CheckKeys.Roic, reason!);
        }

        var level = year.Value >= p.RoicOk ? CheckLevel.Ok : year.Value >= p.RoicWarn ? CheckLevel.Warn : CheckLevel.Alert;
        var notes = new List<string>();
        if (year.Value >= p.RoicVeryHigh)
        {
            notes.Add("very-high");
        }

        if (year.TaxBasis == "notional")
        {
            notes.Add("notional-tax");
        }

        return CheckResult.Of(
            CheckKeys.Roic,
            level,
            figures: [("value", year.Value), ("ok", p.RoicOk), ("warn", p.RoicWarn), ("veryHigh", p.RoicVeryHigh), ("taxRate", year.TaxRate)],
            labels: [("year", year.FiscalYear.ToString(CultureInfo.InvariantCulture)), ("taxBasis", year.TaxBasis)],
            notes: notes);
    }

    /// <summary>How many of the last years reached <see cref="CheckParameters.RoicGood"/>: all or all but one is fine, half or fewer an alert (the same proportion rule as the free cash flow years).</summary>
    public static CheckResult RoicYears(List<MarketFundamentalYear> years, CheckParameters p)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.RoicYears, "no-accounts");
        }

        var window = Enumerable.Range(Math.Max(0, years.Count - p.RoicWindow), Math.Min(p.RoicWindow, years.Count)).Select(index => Roic(years, index, p)).ToList();
        var known = window.Where(r => r.Year is not null).Select(r => r.Year!).ToList();
        if (known.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.RoicYears, window[^1].Reason ?? "few-years");
        }

        if (known.Count < p.RoicMinYears)
        {
            return CheckResult.NoData(CheckKeys.RoicYears, "few-years");
        }

        var good = known.Count(r => r.Value >= p.RoicGood);
        var level = good >= known.Count - 1 ? CheckLevel.Ok : good * 2 <= known.Count ? CheckLevel.Alert : CheckLevel.Warn;
        var notes = known.Any(r => r.TaxBasis == "notional") ? (string[])["notional-tax"] : [];

        return CheckResult.Of(
            CheckKeys.RoicYears,
            level,
            figures: [("good", good), ("known", known.Count), ("threshold", p.RoicGood)],
            labels: [("lastYear", known[^1].FiscalYear.ToString(CultureInfo.InvariantCulture))],
            notes: notes);
    }

    /// <summary>Net income over the average of the opening and closing equity. Negative or zero equity is no data (a ratio over it flatters or inverts nothing); a high figure over heavy debt carries the note <c>leverage-inflated</c>.</summary>
    public static CheckResult Roe(List<MarketFundamentalYear> years, CheckParameters p)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.Roe, "no-accounts");
        }

        var latest = years[^1];
        if (latest.NetIncome is not { } income)
        {
            return CheckResult.NoData(CheckKeys.Roe, "no-net-income");
        }

        if (latest.Equity is not { } equity)
        {
            return CheckResult.NoData(CheckKeys.Roe, "no-equity");
        }

        if (equity <= 0)
        {
            return CheckResult.NoData(CheckKeys.Roe, "negative-equity");
        }

        var average = years.Count > 1 && years[^2] is { } before && before.FiscalYear == latest.FiscalYear - 1 && before.Equity is > 0 and var opening ? (equity + opening) / 2m : equity;
        var value = Math.Round(income / average, 6, MidpointRounding.AwayFromZero);
        var level = value >= p.RoeOk ? CheckLevel.Ok : value >= p.RoeWarn ? CheckLevel.Warn : CheckLevel.Alert;
        var inflated = FunnelAccounts.Leverage(latest).Ratio is { } ratio && ratio > p.DebtAlert;

        return CheckResult.Of(
            CheckKeys.Roe,
            level,
            figures: [("value", value), ("ok", p.RoeOk), ("warn", p.RoeWarn)],
            labels: [("year", latest.FiscalYear.ToString(CultureInfo.InvariantCulture))],
            notes: inflated ? (string[])["leverage-inflated"] : []);
    }

    public static CheckResult NetMargin(List<MarketFundamentalYear> years, CheckParameters p)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.NetMargin, "no-accounts");
        }

        var latest = years[^1];
        if (latest.Revenue is not > 0)
        {
            return CheckResult.NoData(CheckKeys.NetMargin, "no-revenue");
        }

        if (latest.NetIncome is not { } income)
        {
            return CheckResult.NoData(CheckKeys.NetMargin, "no-net-income");
        }

        var value = Math.Round(income / latest.Revenue.Value, 6, MidpointRounding.AwayFromZero);
        var level = value >= p.NetMarginOk ? CheckLevel.Ok : value >= 0m ? CheckLevel.Warn : CheckLevel.Alert;

        return CheckResult.Of(CheckKeys.NetMargin, level, figures: [("value", value), ("ok", p.NetMarginOk)], labels: [("year", latest.FiscalYear.ToString(CultureInfo.InvariantCulture))]);
    }

    /// <summary>Operating income over the interest paid. No interest at all is fine (<c>no-interest-cost</c>); a missing figure is no data, not zero.</summary>
    public static CheckResult InterestCoverage(List<MarketFundamentalYear> years, CheckParameters p)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.InterestCoverage, "no-accounts");
        }

        var latest = years[^1];
        var labels = new List<(string, string)> { ("year", latest.FiscalYear.ToString(CultureInfo.InvariantCulture)) };
        if (latest.OperatingIncome is not { } income)
        {
            return CheckResult.NoData(CheckKeys.InterestCoverage, "no-operating-income");
        }

        if (latest.InterestExpense is not { } interest)
        {
            return CheckResult.NoData(CheckKeys.InterestCoverage, "no-interest-expense");
        }

        if (interest == 0)
        {
            return CheckResult.Of(CheckKeys.InterestCoverage, CheckLevel.Ok, "no-interest-cost", labels: labels);
        }

        var ratio = Math.Round(income / Math.Abs(interest), 4, MidpointRounding.AwayFromZero);
        var level = ratio >= p.CoverageOk ? CheckLevel.Ok : ratio >= p.CoverageAlert ? CheckLevel.Warn : CheckLevel.Alert;

        return CheckResult.Of(CheckKeys.InterestCoverage, level, figures: [("ratio", ratio), ("ok", p.CoverageOk), ("alert", p.CoverageAlert)], labels: labels);
    }
}

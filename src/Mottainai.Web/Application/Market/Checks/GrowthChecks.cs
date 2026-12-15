using System.Globalization;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Checks;

/// <summary>
/// The "is it growing?" question (INV-7b): the compound yearly growth (CAGR) of revenue, earnings per share and free cash flow per share, whether sales grow while profit falls, and the PEG that relates the price-to-earnings ratio to past earnings
/// growth. Pure functions of the normalised accounts: no clock, no I/O. A growth that cannot be measured is <c>NoData</c> with a reason (a non-positive starting point has no growth rate), never a made-up number. Roots are decimal Newton iterations
/// (<see cref="DecimalMath"/>), never <c>Math.Pow</c>.
/// </summary>
public static class GrowthChecks
{
    public enum CagrStatus
    {
        Measured,
        TooFewYears,
        NonPositiveBase,
        LatestNotPositive,
    }

    /// <summary>A growth measured between the first and the last known year of the window. <c>Rate</c> is a fraction (0.096 is 9.6 %) and only means something when <c>Status</c> is <see cref="CagrStatus.Measured"/>.</summary>
    public sealed record Cagr(CagrStatus Status, decimal Rate, int Span, int FirstYear, int LastYear);

    /// <summary>The CAGR of a figure over the latest <see cref="CheckParameters.GrowthWindow"/> years: from the first known year of the window to the last, at least <see cref="CheckParameters.GrowthMinSpan"/> years apart.</summary>
    public static Cagr Growth(IReadOnlyList<MarketFundamentalYear> years, Func<MarketFundamentalYear, decimal?> figure, CheckParameters p)
    {
        var points = years.TakeLast(p.GrowthWindow).Select(y => (y.FiscalYear, Value: figure(y))).Where(x => x.Value is not null).Select(x => (x.FiscalYear, Value: x.Value!.Value)).ToList();
        if (points.Count < 2)
        {
            return new Cagr(CagrStatus.TooFewYears, 0m, 0, 0, 0);
        }

        var (first, last) = (points[0], points[^1]);
        var span = last.FiscalYear - first.FiscalYear;
        if (span < p.GrowthMinSpan)
        {
            return new Cagr(CagrStatus.TooFewYears, 0m, span, first.FiscalYear, last.FiscalYear);
        }

        if (first.Value <= 0)
        {
            return new Cagr(CagrStatus.NonPositiveBase, 0m, span, first.FiscalYear, last.FiscalYear);
        }

        if (last.Value <= 0 || DecimalMath.Root(last.Value / first.Value, span) is not { } root)
        {
            return new Cagr(CagrStatus.LatestNotPositive, 0m, span, first.FiscalYear, last.FiscalYear);
        }

        return new Cagr(CagrStatus.Measured, Math.Round(root - 1m, 6, MidpointRounding.AwayFromZero), span, first.FiscalYear, last.FiscalYear);
    }

    public static decimal? EpsOf(MarketFundamentalYear y) => FunnelAccounts.Eps(y).Value;

    public static decimal? FcfPerShare(MarketFundamentalYear y) =>
        FunnelAccounts.Fcf(y) is { } fcf && FunnelAccounts.Shares(y).Value is { } shares ? fcf / shares : null;

    public static CheckResult Revenue(List<MarketFundamentalYear> years, CheckParameters p)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.RevenueCagr, "no-accounts");
        }

        return years.Any(y => y.Revenue is > 0)
            ? FromGrowth(CheckKeys.RevenueCagr, Growth(years, y => y.Revenue, p), p.RevenueGrowthOk)
            : CheckResult.NoData(CheckKeys.RevenueCagr, "no-revenue");
    }

    public static CheckResult Eps(List<MarketFundamentalYear> years, CheckParameters p) =>
        years.Count == 0 ? CheckResult.NoData(CheckKeys.EpsCagr, "no-accounts") : FromGrowth(CheckKeys.EpsCagr, Growth(years, EpsOf, p), p.EpsGrowthOk);

    /// <summary>Free cash flow per share: up is fine, flat or down is a warning. There is no alert: whether the cash flow is positive is the line "years with positive free cash flow".</summary>
    public static CheckResult FcfPerShareGrowth(List<MarketFundamentalYear> years, CheckParameters p)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.FcfPerShareCagr, "no-accounts");
        }

        var growth = Growth(years, FcfPerShare, p);
        switch (growth.Status)
        {
            case CagrStatus.TooFewYears:
                return CheckResult.NoData(CheckKeys.FcfPerShareCagr, "few-years");
            case CagrStatus.NonPositiveBase:
                return CheckResult.NoData(CheckKeys.FcfPerShareCagr, "non-positive-base");
            case CagrStatus.LatestNotPositive:
                return CheckResult.Of(CheckKeys.FcfPerShareCagr, CheckLevel.Warn, "latest-not-positive", figures: [("years", growth.Span)], labels: Years(growth));
            default:
                return CheckResult.Of(CheckKeys.FcfPerShareCagr, growth.Rate > 0 ? CheckLevel.Ok : CheckLevel.Warn, figures: [("rate", growth.Rate), ("years", growth.Span)], labels: Years(growth));
        }
    }

    /// <summary>Sales that grow while net profit falls: a warning. It needs both growths; a net profit that turned negative counts as a fall.</summary>
    public static CheckResult SalesVsProfit(List<MarketFundamentalYear> years, CheckParameters p)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.SalesVsProfit, "no-accounts");
        }

        if (!years.Any(y => y.Revenue is > 0))
        {
            return CheckResult.NoData(CheckKeys.SalesVsProfit, "no-revenue");
        }

        var sales = Growth(years, y => y.Revenue, p);
        var profit = Growth(years, y => y.NetIncome, p);
        if (sales.Status != CagrStatus.Measured || profit.Status is CagrStatus.TooFewYears or CagrStatus.NonPositiveBase)
        {
            var status = sales.Status != CagrStatus.Measured ? sales.Status : profit.Status;

            return CheckResult.NoData(CheckKeys.SalesVsProfit, status == CagrStatus.NonPositiveBase ? "non-positive-base" : "few-years");
        }

        var profitFell = profit.Status == CagrStatus.LatestNotPositive || profit.Rate < 0;
        var level = sales.Rate > 0 && profitFell ? CheckLevel.Warn : CheckLevel.Ok;
        var figures = new List<(string, decimal)> { ("revenueRate", sales.Rate), ("years", sales.Span) };
        if (profit.Status == CagrStatus.Measured)
        {
            figures.Add(("profitRate", profit.Rate));
        }

        return CheckResult.Of(CheckKeys.SalesVsProfit, level, profit.Status == CagrStatus.LatestNotPositive ? "profit-not-positive" : null, figures: figures, labels: Years(sales));
    }

    /// <summary>The PEG: the price-to-earnings ratio over the yearly growth of earnings per share <b>in percent</b>. The growth is the past one (there is no forecast source), so the line is always information, labelled <c>trailing</c>.</summary>
    public static CheckResult Peg(CheckInput i, List<MarketFundamentalYear> years, CheckParameters p, FxTable fx)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.Peg, "no-accounts");
        }

        var latest = years[^1];
        if (EpsOf(latest) is not { } eps)
        {
            return CheckResult.NoData(CheckKeys.Peg, "no-eps");
        }

        if (eps <= 0)
        {
            return CheckResult.NoData(CheckKeys.Peg, "negative-eps");
        }

        var (price, _) = CheckEngine.PriceInAccounts(i, latest.Currency, fx);
        if (price is not > 0)
        {
            return CheckResult.NoData(CheckKeys.Peg, "no-price");
        }

        var growth = Growth(years, EpsOf, p);
        if (growth.Status == CagrStatus.TooFewYears)
        {
            return CheckResult.NoData(CheckKeys.Peg, "few-years");
        }

        if (growth.Status != CagrStatus.Measured || growth.Rate <= 0)
        {
            return CheckResult.NoData(CheckKeys.Peg, "growth-not-positive");
        }

        var pe = Math.Round(price.Value / eps, 4, MidpointRounding.AwayFromZero);

        return CheckResult.Of(
            CheckKeys.Peg,
            CheckLevel.Info,
            figures: [("peg", Math.Round(pe / (growth.Rate * 100m), 4, MidpointRounding.AwayFromZero)), ("pe", pe), ("growth", growth.Rate), ("years", growth.Span)],
            labels: [.. Years(growth), ("basis", "trailing")]);
    }

    private static CheckResult FromGrowth(string key, Cagr growth, decimal good)
    {
        switch (growth.Status)
        {
            case CagrStatus.TooFewYears:
                return CheckResult.NoData(key, "few-years");
            case CagrStatus.NonPositiveBase:
                return CheckResult.NoData(key, "non-positive-base");
            case CagrStatus.LatestNotPositive:
                return CheckResult.Of(key, CheckLevel.Alert, "latest-not-positive", figures: [("good", good), ("years", growth.Span)], labels: Years(growth));
        }

        var level = growth.Rate >= good ? CheckLevel.Ok : growth.Rate >= 0m ? CheckLevel.Warn : CheckLevel.Alert;

        return CheckResult.Of(key, level, figures: [("rate", growth.Rate), ("good", good), ("years", growth.Span)], labels: Years(growth));
    }

    private static (string, string)[] Years(Cagr growth) =>
        [("firstYear", growth.FirstYear.ToString(CultureInfo.InvariantCulture)), ("lastYear", growth.LastYear.ToString(CultureInfo.InvariantCulture))];
}

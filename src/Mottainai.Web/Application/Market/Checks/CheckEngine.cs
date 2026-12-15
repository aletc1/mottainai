using System.Globalization;
using Mottainai.Web.Application.Market.Classification;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Checks;

/// <summary>
/// The warning checks of one stock as a pure function of stored data: the same input, parameters, rates and as-of instant always give the same results. It reads no clock (the as-of is the run's window, or the moment of an on-demand recompute),
/// no random number and no unordered collection. It gives levels and the figures behind them, never a verdict and never a text. A missing figure is <c>NoData</c> with a reason, never <c>Ok</c>. The figures are the funnel's: the accounts come
/// from the same call, net debt, EBITDA, share growth, free cash flow and the price-to-earnings history from <see cref="FunnelAccounts"/> and <see cref="ValuationCalculator"/>.
/// </summary>
public static class CheckEngine
{
    public static IReadOnlyList<CheckResult> Evaluate(CheckInput input, CheckParameters p, FxTable fx, DateTimeOffset asOf)
    {
        var years = FunnelAccounts.Normalise(input.Years);
        var financial = IsFinancial(input.SectorKey, input.IndustryKey);
        var asOfDate = DateOnly.FromDateTime(asOf.UtcDateTime);

        var results = new List<CheckResult>
        {
            PriceVsRange(input, fx),
            ImpliedReturn(input, p, fx),
            PeVsHistory(input, years, p, fx),
            PeBand(input, years, p, fx),
            GrowthChecks.Peg(input, years, p, fx),
            PFcf(input, years, fx),
            financial ? CheckResult.NotApplicable(CheckKeys.FcfYears, "financial") : FcfYears(years, p),
            financial ? CheckResult.NotApplicable(CheckKeys.MarginTrend, "financial") : MarginTrend(years, p),
            QualityVsSector(input, p),
            financial ? CheckResult.NotApplicable(CheckKeys.Roic, "financial") : ReturnChecks.RoicLatest(years, p),
            financial ? CheckResult.NotApplicable(CheckKeys.RoicYears, "financial") : ReturnChecks.RoicYears(years, p),
            ReturnChecks.Roe(years, p),
            financial ? CheckResult.NotApplicable(CheckKeys.NetMargin, "financial") : ReturnChecks.NetMargin(years, p),
            GrowthChecks.Revenue(years, p),
            GrowthChecks.Eps(years, p),
            GrowthChecks.FcfPerShareGrowth(years, p),
            GrowthChecks.SalesVsProfit(years, p),
            financial ? CheckResult.NotApplicable(CheckKeys.NetDebtEbitda, "financial") : NetDebt(years, p),
            financial ? CheckResult.NotApplicable(CheckKeys.InterestCoverage, "financial") : ReturnChecks.InterestCoverage(years, p),
            Dilution(years, p),
            financial ? CheckResult.NotApplicable(CheckKeys.Payout, "financial") : Payout(years, p),
            MaxDrawdown(input),
            Volatility(input, p),
            Rise(input, p),
            Fall(input, p),
            ReportAge(years, asOfDate, p),
            PriceAge(input, asOfDate, p),
        };

        if (Origin(input, years, results) is { } origin)
        {
            results.Add(origin);
        }

        return results;
    }

    /// <summary>Banks and insurers: their cash flow, margins and debt are not comparable with other companies', which is why the funnel leaves them out too.</summary>
    public static bool IsFinancial(string? sectorKey, string? industryKey) =>
        Taxonomy.Current.Industry(industryKey) is { } industry ? industry.Funnel == "excluded-financial" : sectorKey == "financials";

    // ---------------------------------------------------------------- is it expensive?

    /// <summary>Why a check that needs the weekly run has none, or null when the run has a valuation to read.</summary>
    private static string? FunnelGap(CheckInput i) =>
        !i.RegionRanked ? "no-funnel-region"
        : i.Funnel is null ? "not-evaluated"
        : i.Funnel.Valuation is null ? $"not-in-funnel:{i.Funnel.FailedRule ?? "unknown"}"
        : null;

    internal static (decimal? Price, string Currency) PriceInAccounts(CheckInput i, string accountsCurrency, FxTable fx)
    {
        if (i.Price is not > 0 || i.PriceCurrency is null || i.PriceAt is not { } at)
        {
            return (null, accountsCurrency);
        }

        return (fx.Convert(i.Price.Value, i.PriceCurrency, accountsCurrency, DateOnly.FromDateTime(at.UtcDateTime)), accountsCurrency);
    }

    private static CheckResult PriceVsRange(CheckInput i, FxTable fx)
    {
        if (FunnelGap(i) is { } gap)
        {
            return CheckResult.NoData(CheckKeys.PriceVsRange, gap);
        }

        var range = i.Funnel!.Valuation!;
        if (!range.Available || range.Base is null || range.Pessimistic is null || range.Optimistic is null)
        {
            return CheckResult.NoData(CheckKeys.PriceVsRange, $"no-valuation:{range.Reason}");
        }

        var (price, currency) = PriceInAccounts(i, range.Currency, fx);
        if (price is null)
        {
            return CheckResult.NoData(CheckKeys.PriceVsRange, "no-price");
        }

        var level = price <= range.Base.Value ? CheckLevel.Ok : price <= range.Optimistic.Value ? CheckLevel.Warn : CheckLevel.Alert;

        return CheckResult.Of(
            CheckKeys.PriceVsRange,
            level,
            figures: [("price", Round(price.Value)), ("base", range.Base.Value), ("optimistic", range.Optimistic.Value), ("pessimistic", range.Pessimistic.Value)],
            labels: [("currency", currency), ("run", Day(i.Funnel.AsOf)), ("peSource", range.PeSource ?? string.Empty)]);
    }

    private static CheckResult ImpliedReturn(CheckInput i, CheckParameters p, FxTable fx)
    {
        if (FunnelGap(i) is { } gap)
        {
            return CheckResult.NoData(CheckKeys.ImpliedReturn, gap);
        }

        var range = i.Funnel!.Valuation!;
        if (!range.Available || range.Base is null)
        {
            return CheckResult.NoData(CheckKeys.ImpliedReturn, $"no-valuation:{range.Reason}");
        }

        var (price, _) = PriceInAccounts(i, range.Currency, fx);
        if (price is not > 0)
        {
            return CheckResult.NoData(CheckKeys.ImpliedReturn, "no-price");
        }

        var (_, implied) = ValuationCalculator.ImpliedReturn(range.Base, price.Value, i.Funnel.ValuationYears, range.DividendYield);
        if (implied is not { } value)
        {
            return CheckResult.NoData(CheckKeys.ImpliedReturn, "no-valuation:growth-unmeasurable");
        }

        var figures = new List<(string, decimal)> { ("value", value), ("good", p.GoodReturn) };
        var labels = new List<(string, string)> { ("run", Day(i.Funnel.AsOf)) };
        var notes = new List<string>();
        CheckLevel level;
        if (value >= p.GoodReturn)
        {
            level = CheckLevel.Ok;
        }
        else if (i.Reference is { } reference)
        {
            level = value >= reference.Rate ? CheckLevel.Warn : CheckLevel.Alert;
            figures.Add(("reference", reference.Rate));
            labels.Add(("referenceLabel", reference.Label));
            labels.Add(("referenceDate", Day(reference.AsOf)));
        }
        else
        {
            level = CheckLevel.Warn;
            notes.Add("reference-not-set");
        }

        return CheckResult.Of(CheckKeys.ImpliedReturn, level, figures: figures, labels: labels, notes: notes);
    }

    private static CheckResult PeVsHistory(CheckInput i, List<MarketFundamentalYear> years, CheckParameters p, FxTable fx)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.PeVsHistory, "no-accounts");
        }

        var latest = years[^1];
        if (FunnelAccounts.Eps(latest).Value is not { } eps)
        {
            return CheckResult.NoData(CheckKeys.PeVsHistory, "no-eps");
        }

        if (eps <= 0)
        {
            return CheckResult.NoData(CheckKeys.PeVsHistory, "negative-eps");
        }

        var (price, _) = PriceInAccounts(i, latest.Currency, fx);
        if (price is not > 0)
        {
            return CheckResult.NoData(CheckKeys.PeVsHistory, "no-price");
        }

        var series = years.Select(y => (y.FiscalYear, Eps: FunnelAccounts.Eps(y).Value)).Where(x => x.Eps is not null).Select(x => (x.FiscalYear, Eps: x.Eps!.Value)).ToList();
        var input = new ValuationInput(i.InstrumentId, i.SectorKey ?? string.Empty, latest.Currency, years, null, price, i.Closes);
        var history = ValuationCalculator.OwnPeHistory(input, series, fx).OrderByDescending(h => h.FiscalYear).Take(p.PeHistoryMaxYears).ToList();
        if (history.Count < p.PeHistoryMinPoints)
        {
            return CheckResult.NoData(CheckKeys.PeVsHistory, history.Count == 0 ? "no-history" : "few-pe-points");
        }

        var average = Math.Round(history.Average(h => h.Pe), 4, MidpointRounding.AwayFromZero);
        var current = Math.Round(price.Value / eps, 4, MidpointRounding.AwayFromZero);
        var level = current <= average ? CheckLevel.Ok : current <= average * (1m + p.PeAboveAverage) ? CheckLevel.Warn : CheckLevel.Alert;

        return CheckResult.Of(
            CheckKeys.PeVsHistory,
            level,
            figures: [("current", current), ("average", average), ("points", history.Count), ("aboveWarn", p.PeAboveAverage)],
            labels: [("firstYear", history.Min(h => h.FiscalYear).ToString(CultureInfo.InvariantCulture)), ("lastYear", history.Max(h => h.FiscalYear).ToString(CultureInfo.InvariantCulture))]);
    }

    /// <summary>The absolute price-to-earnings band: between the low and the high is fine, a little outside a warning, far above an alert. The company's own history is the line above.</summary>
    private static CheckResult PeBand(CheckInput i, List<MarketFundamentalYear> years, CheckParameters p, FxTable fx)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.PeBand, "no-accounts");
        }

        var latest = years[^1];
        if (FunnelAccounts.Eps(latest).Value is not { } eps)
        {
            return CheckResult.NoData(CheckKeys.PeBand, "no-eps");
        }

        if (eps <= 0)
        {
            return CheckResult.NoData(CheckKeys.PeBand, "negative-eps");
        }

        var (price, _) = PriceInAccounts(i, latest.Currency, fx);
        if (price is not > 0)
        {
            return CheckResult.NoData(CheckKeys.PeBand, "no-price");
        }

        var pe = Math.Round(price.Value / eps, 4, MidpointRounding.AwayFromZero);
        var level = pe >= p.PeBandLow && pe <= p.PeBandHigh ? CheckLevel.Ok : pe <= p.PeBandAlert ? CheckLevel.Warn : CheckLevel.Alert;

        return CheckResult.Of(
            CheckKeys.PeBand,
            level,
            figures: [("pe", pe), ("low", p.PeBandLow), ("high", p.PeBandHigh), ("alert", p.PeBandAlert)],
            labels: [("year", latest.FiscalYear.ToString(CultureInfo.InvariantCulture))]);
    }

    /// <summary>Price over free cash flow per share, with the free cash flow yield (its inverse). Information only: it is the other way to read the price against the cash the company generates.</summary>
    private static CheckResult PFcf(CheckInput i, List<MarketFundamentalYear> years, FxTable fx)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.PFcf, "no-accounts");
        }

        var latest = years[^1];
        if (FunnelAccounts.Fcf(latest) is not { } fcf)
        {
            return CheckResult.NoData(CheckKeys.PFcf, "no-fcf");
        }

        if (FunnelAccounts.Shares(latest).Value is not { } shares)
        {
            return CheckResult.NoData(CheckKeys.PFcf, "no-shares");
        }

        if (fcf <= 0)
        {
            return CheckResult.NoData(CheckKeys.PFcf, "fcf-not-positive");
        }

        var (price, _) = PriceInAccounts(i, latest.Currency, fx);
        if (price is not > 0)
        {
            return CheckResult.NoData(CheckKeys.PFcf, "no-price");
        }

        var perShare = fcf / shares;

        return CheckResult.Of(
            CheckKeys.PFcf,
            CheckLevel.Info,
            figures: [("ratio", Math.Round(price.Value / perShare, 4, MidpointRounding.AwayFromZero)), ("yield", Math.Round(perShare / price.Value, 6, MidpointRounding.AwayFromZero))],
            labels: [("year", latest.FiscalYear.ToString(CultureInfo.InvariantCulture))]);
    }

    // ---------------------------------------------------------------- is it a good business?

    private static CheckResult FcfYears(List<MarketFundamentalYear> years, CheckParameters p)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.FcfYears, "no-accounts");
        }

        var (_, known, positive) = FunnelAccounts.FcfWindow(years, p.FcfWindow);
        if (known < p.FcfMinYears)
        {
            return CheckResult.NoData(CheckKeys.FcfYears, "few-years");
        }

        // All or all but one is fine; half or fewer is an alert; in between, a warning (4 years: 4 and 3 fine, 2 an alert; 5 years: 5 and 4 fine, 3 a warning, 2 an alert).
        var level = positive >= known - 1 ? CheckLevel.Ok : positive * 2 <= known ? CheckLevel.Alert : CheckLevel.Warn;

        return CheckResult.Of(
            CheckKeys.FcfYears,
            level,
            figures: [("positive", positive), ("known", known), ("window", Math.Min(p.FcfWindow, years.Count))],
            labels: [("lastYear", years[^1].FiscalYear.ToString(CultureInfo.InvariantCulture))]);
    }

    private static CheckResult MarginTrend(List<MarketFundamentalYear> years, CheckParameters p)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.MarginTrend, "no-accounts");
        }

        if (!years.Any(y => y.Revenue is > 0))
        {
            return CheckResult.NoData(CheckKeys.MarginTrend, "no-revenue");
        }

        var margins = years.Where(y => y.Revenue is > 0 && y.OperatingIncome is not null).TakeLast(p.MarginWindow).Select(y => (y.FiscalYear, Margin: y.OperatingIncome!.Value / y.Revenue!.Value)).ToList();
        if (margins.Count < 3)
        {
            return CheckResult.NoData(CheckKeys.MarginTrend, "few-years");
        }

        var falls = 0;
        for (var k = margins.Count - 1; k >= 1 && margins[k].Margin - margins[k - 1].Margin < -p.MarginTolerance; k--)
        {
            falls++;
        }

        var level = falls >= p.MarginFallsAlert ? CheckLevel.Alert : falls >= p.MarginFallsWarn ? CheckLevel.Warn : CheckLevel.Ok;

        return CheckResult.Of(
            CheckKeys.MarginTrend,
            level,
            figures: [("falls", falls), ("latest", Math.Round(margins[^1].Margin, 6, MidpointRounding.AwayFromZero)), ("earliest", Math.Round(margins[0].Margin, 6, MidpointRounding.AwayFromZero)), ("years", margins.Count), ("warn", p.MarginFallsWarn), ("alert", p.MarginFallsAlert)],
            labels: [("lastYear", margins[^1].FiscalYear.ToString(CultureInfo.InvariantCulture)), ("firstYear", margins[0].FiscalYear.ToString(CultureInfo.InvariantCulture))]);
    }

    private static CheckResult QualityVsSector(CheckInput i, CheckParameters p)
    {
        if (!i.RegionRanked)
        {
            return CheckResult.NoData(CheckKeys.QualityVsSector, "no-funnel-region");
        }

        if (i.Funnel is null)
        {
            return CheckResult.NoData(CheckKeys.QualityVsSector, "not-evaluated");
        }

        if (i.Funnel.QualityPct is not { } pct)
        {
            return CheckResult.NoData(CheckKeys.QualityVsSector, i.Funnel.Stage < 3 ? $"not-in-funnel:{i.Funnel.FailedRule ?? "unknown"}" : "no-quality");
        }

        var level = pct >= p.QualityOk ? CheckLevel.Ok : pct >= p.QualityAverage ? CheckLevel.Info : pct >= p.QualityLow ? CheckLevel.Warn : CheckLevel.Alert;

        return CheckResult.Of(
            CheckKeys.QualityVsSector,
            level,
            figures: [("percentile", pct), ("ok", p.QualityOk), ("average", p.QualityAverage), ("low", p.QualityLow)],
            labels: [("run", Day(i.Funnel.AsOf)), ("peers", i.Funnel.PeerLevel ?? "sector")]);
    }

    // ---------------------------------------------------------------- can it handle its debt?

    private static CheckResult NetDebt(List<MarketFundamentalYear> years, CheckParameters p)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.NetDebtEbitda, "no-accounts");
        }

        var latest = years[^1];
        var leverage = FunnelAccounts.Leverage(latest);
        var labels = new List<(string, string)> { ("year", latest.FiscalYear.ToString(CultureInfo.InvariantCulture)), ("netDebtBasis", leverage.NetDebtBasis ?? string.Empty), ("ebitdaBasis", leverage.EbitdaBasis ?? string.Empty) };
        if (leverage.NetDebt is not { } netDebt)
        {
            return CheckResult.NoData(CheckKeys.NetDebtEbitda, "no-net-debt");
        }

        if (netDebt <= 0)
        {
            return CheckResult.Of(CheckKeys.NetDebtEbitda, CheckLevel.Ok, "net-cash", labels: labels);
        }

        if (leverage.Ebitda is not { } ebitda)
        {
            return CheckResult.NoData(CheckKeys.NetDebtEbitda, "no-ebitda");
        }

        if (ebitda <= 0)
        {
            return CheckResult.Of(CheckKeys.NetDebtEbitda, CheckLevel.Alert, "ebitda-not-positive", labels: labels);
        }

        var ratio = leverage.Ratio!.Value;
        var level = ratio < p.DebtWarn ? CheckLevel.Ok : ratio <= p.DebtAlert ? CheckLevel.Warn : CheckLevel.Alert;

        return CheckResult.Of(CheckKeys.NetDebtEbitda, level, figures: [("ratio", ratio), ("warn", p.DebtWarn), ("alert", p.DebtAlert)], labels: labels);
    }

    private static CheckResult Dilution(List<MarketFundamentalYear> years, CheckParameters p)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.Dilution, "no-accounts");
        }

        var latest = years[^1];
        if (FunnelAccounts.ShareGrowth(years, latest, p.ShareGrowthYears) is not { } shares)
        {
            return CheckResult.NoData(CheckKeys.Dilution, "no-shares");
        }

        var level = shares.Growth < p.DilutionWarn ? CheckLevel.Ok : shares.Growth <= p.DilutionAlert ? CheckLevel.Warn : CheckLevel.Alert;

        return CheckResult.Of(
            CheckKeys.Dilution,
            level,
            figures: [("growth", shares.Growth), ("warn", p.DilutionWarn), ("alert", p.DilutionAlert), ("years", p.ShareGrowthYears)],
            labels: [("year", latest.FiscalYear.ToString(CultureInfo.InvariantCulture)), ("basis", shares.Basis)]);
    }

    private static CheckResult Payout(List<MarketFundamentalYear> years, CheckParameters p)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.Payout, "no-accounts");
        }

        var latest = years[^1];
        var labels = new List<(string, string)> { ("year", latest.FiscalYear.ToString(CultureInfo.InvariantCulture)) };
        if (latest.DividendsPaid is not { } paid)
        {
            return CheckResult.NoData(CheckKeys.Payout, "no-dividend-data");
        }

        var dividends = Math.Abs(paid);
        if (dividends == 0)
        {
            return CheckResult.Of(CheckKeys.Payout, CheckLevel.Info, "no-dividend", labels: labels);
        }

        if (FunnelAccounts.Fcf(latest) is not { } fcf)
        {
            return CheckResult.NoData(CheckKeys.Payout, "no-fcf");
        }

        if (fcf <= 0)
        {
            return CheckResult.Of(CheckKeys.Payout, CheckLevel.Alert, "fcf-not-positive", labels: labels);
        }

        var payout = Math.Round(dividends / fcf, 6, MidpointRounding.AwayFromZero);
        var level = payout < p.PayoutWarn ? CheckLevel.Ok : payout <= p.PayoutAlert ? CheckLevel.Warn : CheckLevel.Alert;

        return CheckResult.Of(CheckKeys.Payout, level, figures: [("payout", payout), ("warn", p.PayoutWarn), ("alert", p.PayoutAlert)], labels: labels);
    }

    // ---------------------------------------------------------------- is it risky?

    private static CheckResult MaxDrawdown(CheckInput i)
    {
        if (i.Risk?.MaxDrawdown is not { } drawdown)
        {
            return CheckResult.NoData(CheckKeys.MaxDrawdown, "no-history");
        }

        return CheckResult.Of(
            CheckKeys.MaxDrawdown,
            CheckLevel.Info,
            figures: [("drawdown", drawdown), ("years", i.Risk.YearsOfHistory)],
            labels: [("asOf", i.Risk.AsOfDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))]);
    }

    private static CheckResult Volatility(CheckInput i, CheckParameters p)
    {
        if (i.Risk?.Volatility is not { } volatility)
        {
            return CheckResult.NoData(CheckKeys.Volatility, "no-history");
        }

        if (i.RegionVolatility is not { } region || region.Peers < p.MinRegionPeersForVolatility || region.Median <= 0)
        {
            return CheckResult.NoData(CheckKeys.Volatility, "few-region-peers");
        }

        var ratio = Math.Round(volatility / region.Median, 4, MidpointRounding.AwayFromZero);
        var level = ratio <= p.VolatilityWarn ? CheckLevel.Ok : ratio <= p.VolatilityAlert ? CheckLevel.Warn : CheckLevel.Alert;

        return CheckResult.Of(
            CheckKeys.Volatility,
            level,
            figures: [("volatility", volatility), ("median", region.Median), ("ratio", ratio), ("peers", region.Peers), ("warn", p.VolatilityWarn), ("alert", p.VolatilityAlert)],
            labels: [("region", i.Region?.ToString() ?? string.Empty)]);
    }

    private static decimal? Move(CheckInput i) => i.Moves is { BaseClose: > 0 } m ? Math.Round(m.LastClose / m.BaseClose - 1m, 6, MidpointRounding.AwayFromZero) : null;

    private static CheckResult Rise(CheckInput i, CheckParameters p)
    {
        if (Move(i) is not { } move)
        {
            return CheckResult.NoData(CheckKeys.Rise12M, "no-history");
        }

        var level = move < p.RiseWarn ? CheckLevel.Ok : move <= p.RiseAlert ? CheckLevel.Warn : CheckLevel.Alert;

        return CheckResult.Of(CheckKeys.Rise12M, level, figures: [("move", move), ("warn", p.RiseWarn), ("alert", p.RiseAlert)], labels: MoveLabels(i.Moves!));
    }

    private static CheckResult Fall(CheckInput i, CheckParameters p)
    {
        if (Move(i) is not { } move)
        {
            return CheckResult.NoData(CheckKeys.Fall12M, "no-history");
        }

        var fall = -move;
        var level = fall < p.FallWarn ? CheckLevel.Ok : fall <= p.FallAlert ? CheckLevel.Warn : CheckLevel.Alert;

        return CheckResult.Of(CheckKeys.Fall12M, level, figures: [("move", move), ("warn", p.FallWarn), ("alert", p.FallAlert)], labels: MoveLabels(i.Moves!));
    }

    private static (string, string)[] MoveLabels(CheckMoves m) => [("from", Day(m.BaseDate)), ("to", Day(m.LastDate))];

    // ---------------------------------------------------------------- is the data reliable?

    private static CheckResult ReportAge(List<MarketFundamentalYear> years, DateOnly asOf, CheckParameters p)
    {
        if (years.Count == 0)
        {
            return CheckResult.NoData(CheckKeys.ReportAge, "no-accounts");
        }

        var latest = years[^1];
        var official = AccountSources.IsOfficial(latest.Source) && latest.FiledOn is not null;
        var from = official ? latest.FiledOn!.Value : latest.PeriodEnd;
        var months = Math.Max(0m, Math.Round((asOf.DayNumber - from.DayNumber) / 30.4375m, 1, MidpointRounding.AwayFromZero));
        var level = months < p.ReportWarnMonths ? CheckLevel.Ok : months <= p.ReportAlertMonths ? CheckLevel.Warn : CheckLevel.Alert;

        return CheckResult.Of(
            CheckKeys.ReportAge,
            level,
            figures: [("months", months), ("warn", p.ReportWarnMonths), ("alert", p.ReportAlertMonths), ("fiscalYear", latest.FiscalYear)],
            labels: [("basis", official ? "filed" : "period-end"), ("date", Day(from)), ("source", latest.Source)],
            notes: official ? (string[])[] : ["approximate"]);
    }

    private static CheckResult PriceAge(CheckInput i, DateOnly asOf, CheckParameters p)
    {
        if (i.PriceAt is not { } at || i.Price is not > 0)
        {
            return CheckResult.Of(CheckKeys.PriceAge, CheckLevel.Alert, "no-price");
        }

        var date = DateOnly.FromDateTime(at.UtcDateTime);
        var days = Math.Max(0, asOf.DayNumber - date.DayNumber);
        // "The latest session or the one before": the last two weekdays up to the as-of day (no holiday calendar exists).
        var level = date >= PreviousWeekday(LastWeekday(asOf)) ? CheckLevel.Ok : days <= p.PriceAlertDays ? CheckLevel.Warn : CheckLevel.Alert;

        return CheckResult.Of(CheckKeys.PriceAge, level, figures: [("days", days), ("alert", p.PriceAlertDays)], labels: [("date", Day(date))]);
    }

    private static DateOnly LastWeekday(DateOnly d)
    {
        while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            d = d.AddDays(-1);
        }

        return d;
    }

    private static DateOnly PreviousWeekday(DateOnly d) => LastWeekday(d.AddDays(-1));

    /// <summary>The origin of what the other lines rest on, as notes: a personal-use source, a draft or corrected classification, a figure that was derived or inferred, and the checks that lack enough data. A row only when there is something to say.</summary>
    private static CheckResult? Origin(CheckInput i, List<MarketFundamentalYear> years, List<CheckResult> others)
    {
        var notes = new List<string>();
        if (years.Count > 0 && AccountSources.IsPersonalUse(years[^1].Source))
        {
            notes.Add("personal-use-source");
        }

        switch (i.ClassificationOrigin)
        {
            case ClassificationOrigin.Yahoo:
                notes.Add("sector:draft-map");
                break;
            case ClassificationOrigin.Manual:
                notes.Add("sector:manual");
                break;
            case ClassificationOrigin.Wikidata:
                notes.Add("sector:wikidata");
                break;
        }

        foreach (var (figure, flags) in i.FigureFlags.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            foreach (var flag in flags.Where(f => f is "derived" or "inferred" or "depreciation-only" or "fallback" or "ifrs18-break").Order(StringComparer.Ordinal))
            {
                notes.Add($"figure:{figure}:{flag}");
            }
        }

        notes.AddRange(others.Where(r => r.Level == CheckLevel.NoData && IsDataShortage(r.Reason)).Select(r => $"not-enough-data:{r.Key}"));

        return notes.Count == 0 ? null : CheckResult.Of(CheckKeys.Origin, CheckLevel.Info, notes: notes.Distinct(StringComparer.Ordinal));
    }

    private static bool IsDataShortage(string? reason) =>
        reason is not null && !reason.StartsWith("not-in-funnel", StringComparison.Ordinal) && reason is not ("no-funnel-region" or "not-evaluated");

    private static decimal Round(decimal value) => Math.Round(value, 4, MidpointRounding.AwayFromZero);

    private static string Day(DateTimeOffset at) => Day(DateOnly.FromDateTime(at.UtcDateTime));

    private static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

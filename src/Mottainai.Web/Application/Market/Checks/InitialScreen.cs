using System.Globalization;
using Mottainai.Web.Application.Market.Funnel;

namespace Mottainai.Web.Application.Market.Checks;

/// <summary>
/// The nine-criterion initial screen of the long-term method (INV-7b): a market cap above a floor, revenue and earnings-per-share growth, ROIC, ROE, net margin, net debt over EBITDA, positive free cash flow and a price-to-earnings in a band. It is a
/// pure function of what the checks already computed (so the page and the screen never disagree) plus the market cap and the latest free cash flow. A criterion is <b>never</b> a check level: it cannot be an alert, so it neither hides a stock from the
/// "no alerts" filters nor counts in the checks' summary. What cannot be judged is <see cref="ScreenOutcome.NoData"/>, never met.
/// </summary>
public static class InitialScreen
{
    public static InitialScreenResult Evaluate(CheckInput input, IReadOnlyList<CheckResult> results, CheckParameters p, FxTable fx, DateTimeOffset asOf)
    {
        var byKey = results.ToDictionary(r => r.Key, StringComparer.Ordinal);
        var years = FunnelAccounts.Normalise(input.Years);

        return new InitialScreenResult(
        [
            MarketCap(input, p, fx, asOf),
            FromFigure(ScreenKeys.RevenueCagr, byKey[CheckKeys.RevenueCagr], "rate", v => v >= p.ScreenRevenueGrowth, p.ScreenRevenueGrowth),
            FromFigure(ScreenKeys.EpsCagr, byKey[CheckKeys.EpsCagr], "rate", v => v >= p.ScreenEpsGrowth, p.ScreenEpsGrowth),
            FromFigure(ScreenKeys.Roic, byKey[CheckKeys.Roic], "value", v => v >= p.ScreenRoic, p.ScreenRoic),
            FromFigure(ScreenKeys.Roe, byKey[CheckKeys.Roe], "value", v => v >= p.ScreenRoe, p.ScreenRoe),
            FromFigure(ScreenKeys.NetMargin, byKey[CheckKeys.NetMargin], "value", v => v >= p.ScreenNetMargin, p.ScreenNetMargin),
            NetDebt(byKey[CheckKeys.NetDebtEbitda], p),
            FcfPositive(years, CheckEngine.IsFinancial(input.SectorKey, input.IndustryKey)),
            FromFigure(ScreenKeys.PeBand, byKey[CheckKeys.PeBand], "pe", v => v >= p.ScreenPeLow && v <= p.ScreenPeHigh, p.ScreenPeLow, p.ScreenPeHigh),
        ]);
    }

    private static ScreenLine MarketCap(CheckInput input, CheckParameters p, FxTable fx, DateTimeOffset asOf)
    {
        if (input.MarketCap is not > 0 || input.MarketCapCurrency is null)
        {
            return ScreenLine.Of(ScreenKeys.MarketCap, ScreenOutcome.NoData, "no-market-cap");
        }

        // The floor is in US dollars, converted at the day's rate like every other amount of the checks: a currency with no rate is an unknown cap, never a guess.
        if (fx.Convert(input.MarketCap.Value, input.MarketCapCurrency, "USD", DateOnly.FromDateTime(asOf.UtcDateTime)) is not { } usd)
        {
            return ScreenLine.Of(ScreenKeys.MarketCap, ScreenOutcome.NoData, "no-fx");
        }

        return ScreenLine.Of(ScreenKeys.MarketCap, usd >= p.ScreenMinMarketCapUsd ? ScreenOutcome.Met : ScreenOutcome.NotMet, figures: [("value", Math.Round(usd, 0, MidpointRounding.AwayFromZero)), ("threshold", p.ScreenMinMarketCapUsd)]);
    }

    /// <summary>A criterion read from the figure a check already stores. A check without data, or one that does not apply, says the same here; a check that alerted because the starting point was not positive is not met.</summary>
    private static ScreenLine FromFigure(string key, CheckResult check, string figure, Func<decimal, bool> meets, params decimal[] thresholds)
    {
        var labels = check.Labels.Where(l => l.Key is "year" or "firstYear" or "lastYear" or "taxBasis").Select(l => (l.Key, l.Value)).ToList();
        if (check.Level == CheckLevel.NotApplicable)
        {
            return ScreenLine.Of(key, ScreenOutcome.NotApplicable, check.Reason);
        }

        if (check.Level == CheckLevel.NoData)
        {
            return ScreenLine.Of(key, ScreenOutcome.NoData, check.Reason);
        }

        if (!check.Figures.TryGetValue(figure, out var value))
        {
            return check.Level == CheckLevel.Alert ? ScreenLine.Of(key, ScreenOutcome.NotMet, check.Reason, labels: labels) : ScreenLine.Of(key, ScreenOutcome.NoData, check.Reason ?? "no-figure");
        }

        var figures = new List<(string, decimal)> { ("value", value) };
        figures.AddRange(thresholds.Length == 2 ? [("low", thresholds[0]), ("high", thresholds[1])] : [("threshold", thresholds[0])]);

        return ScreenLine.Of(key, meets(value) ? ScreenOutcome.Met : ScreenOutcome.NotMet, figures: figures, labels: labels);
    }

    private static ScreenLine NetDebt(CheckResult check, CheckParameters p)
    {
        if (check.Level == CheckLevel.NotApplicable)
        {
            return ScreenLine.Of(ScreenKeys.NetDebtEbitda, ScreenOutcome.NotApplicable, check.Reason);
        }

        if (check.Level == CheckLevel.NoData)
        {
            return ScreenLine.Of(ScreenKeys.NetDebtEbitda, ScreenOutcome.NoData, check.Reason);
        }

        // More cash than debt passes; debt over an EBITDA that is not positive fails.
        if (check.Reason == "net-cash")
        {
            return ScreenLine.Of(ScreenKeys.NetDebtEbitda, ScreenOutcome.Met, "net-cash", figures: [("threshold", p.ScreenMaxNetDebtEbitda)]);
        }

        if (!check.Figures.TryGetValue("ratio", out var ratio))
        {
            return ScreenLine.Of(ScreenKeys.NetDebtEbitda, ScreenOutcome.NotMet, check.Reason, figures: [("threshold", p.ScreenMaxNetDebtEbitda)]);
        }

        return ScreenLine.Of(ScreenKeys.NetDebtEbitda, ratio < p.ScreenMaxNetDebtEbitda ? ScreenOutcome.Met : ScreenOutcome.NotMet, figures: [("value", ratio), ("threshold", p.ScreenMaxNetDebtEbitda)]);
    }

    private static ScreenLine FcfPositive(List<Domain.Market.MarketFundamentalYear> years, bool financial)
    {
        if (financial)
        {
            return ScreenLine.Of(ScreenKeys.FcfPositive, ScreenOutcome.NotApplicable, "financial");
        }

        if (years.Count == 0)
        {
            return ScreenLine.Of(ScreenKeys.FcfPositive, ScreenOutcome.NoData, "no-accounts");
        }

        var latest = years[^1];
        if (FunnelAccounts.Fcf(latest) is not { } fcf)
        {
            return ScreenLine.Of(ScreenKeys.FcfPositive, ScreenOutcome.NoData, "no-fcf");
        }

        return ScreenLine.Of(ScreenKeys.FcfPositive, fcf > 0 ? ScreenOutcome.Met : ScreenOutcome.NotMet, labels: [("year", latest.FiscalYear.ToString(CultureInfo.InvariantCulture))]);
    }
}

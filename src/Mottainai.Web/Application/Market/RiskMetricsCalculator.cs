namespace Mottainai.Web.Application.Market;

/// <summary>
/// The risk and return figures of the asset page, computed from a daily series (ascending dates, one value per day). Definitions, all documented in docs/market-data.md:
/// <list type="bullet">
/// <item>the window is the whole history, up to the last 10 years; the year fraction is days / 365.25;</item>
/// <item>annualised return is the compound rate between the first and last value of the window (and of the last 5 years);</item>
/// <item>volatility is the sample standard deviation of daily log returns times √252;</item>
/// <item>maximum drawdown is the worst fall from a running peak;</item>
/// <item>best and worst year are calendar years that have a previous year-end in the window, the current year excluded;</item>
/// <item>worst 12 months and the share of positive months use the last value of each month;</item>
/// <item>the ratio is the annualised return over the volatility.</item>
/// </list>
/// Prices are decimal; the statistics are computed in floating point and returned rounded to 6 decimals (they are ratios, not money).
/// </summary>
public static class RiskMetricsCalculator
{
    private const double YearDays = 365.25;
    private const int TradingDays = 252;
    private const int MaxWindowYears = 10;

    public static RiskMetrics? Calculate(IReadOnlyList<PricePoint> series)
    {
        if (series.Count < 2)
        {
            return null;
        }

        var asOf = series[^1].Date;
        var historyYears = Years(series[0].Date, asOf);
        var window = FromDate(series, asOf.AddYears(-MaxWindowYears));
        var windowYears = Years(window[0].Date, asOf);
        if (windowYears <= 0)
        {
            return null;
        }

        var start = (double)window[0].Value;
        var end = (double)window[^1].Value;
        var annualised = Annualise(start, end, windowYears);
        var annualised5 = historyYears >= 5 ? Annualise5(series, asOf) : null;
        var volatility = Volatility(window);
        var (best, worst) = Years(window, asOf.Year);
        var months = MonthEnds(window);

        return new RiskMetrics(
            asOf,
            Round(historyYears) ?? 0,
            Round(windowYears) ?? 0,
            Round(annualised),
            Round(annualised5),
            Round(volatility),
            Round(MaxDrawdown(window)),
            best?.Year,
            Round(best?.Return),
            worst?.Year,
            Round(worst?.Return),
            Round(end / start - 1),
            Round(Worst12Months(months)),
            Round(annualised is { } a && volatility is > 0 ? a / volatility : null),
            Round(PositiveMonths(months)));
    }

    private static double Years(DateOnly from, DateOnly to) => (to.DayNumber - from.DayNumber) / YearDays;

    /// <summary>The series from the last point on or before <paramref name="date"/> (or from the start when the history is shorter).</summary>
    private static List<PricePoint> FromDate(IReadOnlyList<PricePoint> series, DateOnly date)
    {
        var index = 0;
        for (var i = 0; i < series.Count && series[i].Date <= date; i++)
        {
            index = i;
        }

        return [.. series.Skip(index)];
    }

    private static double? Annualise(double start, double end, double years) =>
        start > 0 && end > 0 && years > 0 ? Math.Pow(end / start, 1 / years) - 1 : null;

    private static double? Annualise5(IReadOnlyList<PricePoint> series, DateOnly asOf)
    {
        var five = FromDate(series, asOf.AddYears(-5));

        return Annualise((double)five[0].Value, (double)five[^1].Value, Years(five[0].Date, asOf));
    }

    private static double? Volatility(List<PricePoint> window)
    {
        var returns = new List<double>(window.Count);
        for (var i = 1; i < window.Count; i++)
        {
            if (window[i - 1].Value > 0 && window[i].Value > 0)
            {
                returns.Add(Math.Log((double)window[i].Value / (double)window[i - 1].Value));
            }
        }

        if (returns.Count < 2)
        {
            return null;
        }

        var mean = returns.Average();
        var variance = returns.Sum(r => (r - mean) * (r - mean)) / (returns.Count - 1);

        return Math.Sqrt(variance) * Math.Sqrt(TradingDays);
    }

    private static double? MaxDrawdown(List<PricePoint> window)
    {
        var peak = 0d;
        var worst = 0d;
        foreach (var point in window)
        {
            var value = (double)point.Value;
            peak = Math.Max(peak, value);
            if (peak > 0)
            {
                worst = Math.Min(worst, value / peak - 1);
            }
        }

        return worst;
    }

    private static ((int Year, double Return)? Best, (int Year, double Return)? Worst) Years(List<PricePoint> window, int currentYear)
    {
        var yearEnds = window.GroupBy(p => p.Date.Year).ToDictionary(g => g.Key, g => (double)g.Last().Value);
        (int Year, double Return)? best = null, worst = null;
        foreach (var (year, value) in yearEnds.Where(y => y.Key < currentYear && yearEnds.ContainsKey(y.Key - 1)).OrderBy(y => y.Key))
        {
            var change = value / yearEnds[year - 1] - 1;
            best = best is null || change > best.Value.Return ? (year, change) : best;
            worst = worst is null || change < worst.Value.Return ? (year, change) : worst;
        }

        return (best, worst);
    }

    private static List<double> MonthEnds(List<PricePoint> window) =>
        [.. window.GroupBy(p => (p.Date.Year, p.Date.Month)).OrderBy(g => g.Key).Select(g => (double)g.Last().Value)];

    private static double? Worst12Months(List<double> months)
    {
        double? worst = null;
        for (var i = 12; i < months.Count; i++)
        {
            var change = months[i] / months[i - 12] - 1;
            worst = worst is null || change < worst ? change : worst;
        }

        return worst;
    }

    private static double? PositiveMonths(List<double> months)
    {
        if (months.Count < 2)
        {
            return null;
        }

        var positive = 0;
        for (var i = 1; i < months.Count; i++)
        {
            positive += months[i] > months[i - 1] ? 1 : 0;
        }

        return (double)positive / (months.Count - 1);
    }

    private static decimal? Round(double? value) => value is { } v && double.IsFinite(v) ? Math.Round((decimal)v, 6) : null;
}

using System.Globalization;
using Mottainai.Web.Application.Market;

namespace Mottainai.MarketTools;

/// <summary>
/// When a metric differs from the reference, which definition would reproduce it? Prints volatility, maximum drawdown, worst year and the 5-year annualised figure on several bases (daily, weekly and
/// month-end closes; raw and dividend-adjusted) over the 10-year window. It is a diagnosis for a person to read, not a tuner: the definition in the application is chosen from the evidence, once.
/// </summary>
internal static class Diagnose
{
    public static void Print(IReadOnlyList<DailyBar> bars, DateOnly asOf)
    {
        var window = bars.Where(b => b.Date >= asOf.AddYears(-10) && b.Date <= asOf).ToList();
        Console.WriteLine("  diagnosis (10-year window)         vol    maxDD  worstYear  5y annualised");
        foreach (var (name, adjusted) in new[] { ("close", false), ("adjusted close", true) })
        {
            decimal Value(DailyBar b) => adjusted ? b.AdjClose : b.Close;
            Row($"daily {name}", window.Select(b => (b.Date, Value(b))).ToList(), asOf);
            Row($"weekly {name}", window.GroupBy(b => System.Globalization.ISOWeek.GetYear(b.Date.ToDateTime(TimeOnly.MinValue)) * 100 + ISOWeek.GetWeekOfYear(b.Date.ToDateTime(TimeOnly.MinValue))).Select(g => g.Last()).Select(b => (b.Date, Value(b))).ToList(), asOf);
            Row($"month-end {name}", window.GroupBy(b => (b.Date.Year, b.Date.Month)).Select(g => g.Last()).Select(b => (b.Date, Value(b))).ToList(), asOf);
        }
    }

    /// <summary>The reference shows a shorter window than ours and euros: the same figures over its window, in the quoted currency and converted day by day with the ECB rates.</summary>
    public static async Task ReferenceWindowAsync(IFxRateSource source, DailyHistory history, DateOnly asOf, decimal years, CancellationToken cancellationToken)
    {
        var table = new FxTable((await source.GetHistoryAsync(cancellationToken)).SelectMany(day => day.PerEur.Select(rate => new Mottainai.Web.Domain.Market.FxRate { RateDate = day.Date, Currency = rate.Key, EurRate = rate.Value, Source = "ecb" })));
        var start = asOf.AddDays((int)(-(double)years * 365.25));
        var bars = history.Bars.Where(b => b.Date >= start && b.Date <= asOf).ToList();
        foreach (var (name, series) in new[]
        {
            ($"{history.Currency}", bars.Select(b => new PricePoint(b.Date, b.Close)).ToList()),
            ("EUR (daily ECB)", bars.Select(b => (b.Date, Value: table.Convert(b.Close, history.Currency!, "EUR", b.Date))).Where(p => p.Value is not null).Select(p => new PricePoint(p.Date, p.Value!.Value)).ToList())
        })
        {
            if (RiskMetricsCalculator.Calculate(series) is { } risk)
            {
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  window {years} y in {name,-16} annualised {risk.AnnualisedReturn:P1}  5y {risk.AnnualisedReturn5Y:P1}  vol {risk.Volatility:P1}  maxDD {risk.MaxDrawdown:P1}  total {risk.TotalReturn:P1}  worst12m {risk.Worst12Months:P1}  ratio {risk.ReturnRiskRatio:0.00}"));
            }
        }
    }

    /// <summary>Calendar-year returns, from the previous year's last close and from the year's own first close, for the years that matter in the comparison.</summary>
    public static void Years(IReadOnlyList<DailyBar> bars, DateOnly asOf)
    {
        foreach (var year in Enumerable.Range(asOf.Year - 6, 6))
        {
            var inYear = bars.Where(b => b.Date.Year == year).ToList();
            var before = bars.LastOrDefault(b => b.Date.Year == year - 1);
            if (inYear.Count == 0 || before is null)
            {
                continue;
            }

            var fromPrevious = (double)(inYear[^1].Close / before.Close) - 1;
            var fromFirst = (double)(inYear[^1].Close / inYear[0].Close) - 1;
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  year {year}: from previous close {fromPrevious,8:P1}   from first close {fromFirst,8:P1}"));
        }
    }

    private static void Row(string name, List<(DateOnly Date, decimal Value)> points, DateOnly asOf)
    {
        if (points.Count < 3)
        {
            return;
        }

        var returns = points.Zip(points.Skip(1), (a, b) => Math.Log((double)(b.Value / a.Value))).ToList();
        var mean = returns.Average();
        var sd = Math.Sqrt(returns.Sum(r => (r - mean) * (r - mean)) / (returns.Count - 1));
        var perYear = returns.Count / Years(points[0].Date, points[^1].Date);
        double peak = 0, drawdown = 0;
        foreach (var point in points)
        {
            peak = Math.Max(peak, (double)point.Value);
            drawdown = Math.Min(drawdown, (double)point.Value / peak - 1);
        }

        double? worst = null;
        foreach (var year in points.Select(p => p.Date.Year).Distinct().Where(y => y < asOf.Year))
        {
            var before = points.LastOrDefault(p => p.Date.Year == year - 1);
            var inYear = points.Where(p => p.Date.Year == year).ToList();
            if (before == default || inYear.Count == 0)
            {
                continue;
            }

            var change = (double)(inYear[^1].Value / before.Value) - 1;
            worst = worst is null ? change : Math.Min(worst.Value, change);
        }

        var start5 = points.FirstOrDefault(p => p.Date >= asOf.AddYears(-5));
        var five = start5 == default ? double.NaN : Math.Pow((double)(points[^1].Value / start5.Value), 1 / Years(start5.Date, points[^1].Date)) - 1;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {name,-26} {sd * Math.Sqrt(perYear),8:P1} {drawdown,8:P1} {worst,10:P1} {five,10:P1}"));
    }

    private static double Years(DateOnly from, DateOnly to) => (to.DayNumber - from.DayNumber) / 365.25;
}

using System.Globalization;

namespace Mottainai.Web.Application.Market;

/// <summary>
/// How much of a price series a model gets (INV-2). A model reads a series as text, so it is thinned: one point per day for a month or six, per week for a year, per month for five
/// years or all of it (per quarter beyond <see cref="MaxPoints"/> months), always the last bar of the period. Intraday is never offered. Pure, so the rules are tested alone.
/// </summary>
public static class HistoryGranularity
{
    public const int MaxPoints = 400;

    public const string Daily = "daily";
    public const string Weekly = "weekly";
    public const string Monthly = "monthly";
    public const string Quarterly = "quarterly";

    /// <summary>The granularity a range is served at, or null for a range that is not daily history (<c>1D</c> is intraday).</summary>
    public static string? ForRange(string range) => range.ToUpperInvariant() switch
    {
        "1M" or "6M" => Daily,
        "1Y" => Weekly,
        "5Y" or "MAX" => Monthly,
        _ => null,
    };

    /// <summary>The thinned series (ascending) and the granularity actually used. A series that is still longer than <see cref="MaxPoints"/> keeps evenly spaced points and its last one.</summary>
    public static (IReadOnlyList<PricePoint> Points, string Granularity) Thin(IReadOnlyList<PricePoint> points, string range)
    {
        var granularity = ForRange(range) ?? throw new ArgumentOutOfRangeException(nameof(range));
        var ordered = points.OrderBy(p => p.Date).ToList();
        var thinned = Pick(ordered, granularity);
        if (thinned.Count > MaxPoints && granularity == Monthly)
        {
            granularity = Quarterly;
            thinned = Pick(ordered, Quarterly);
        }

        return (Cap(thinned), granularity);
    }

    private static List<PricePoint> Pick(List<PricePoint> ordered, string granularity) =>
        granularity == Daily ? ordered : ordered.GroupBy(p => PeriodKey(p.Date, granularity)).Select(g => g.Last()).ToList();

    private static string PeriodKey(DateOnly date, string granularity) => granularity switch
    {
        Weekly => string.Create(CultureInfo.InvariantCulture, $"{ISOWeek.GetYear(date.ToDateTime(TimeOnly.MinValue))}-W{ISOWeek.GetWeekOfYear(date.ToDateTime(TimeOnly.MinValue))}"),
        Monthly => string.Create(CultureInfo.InvariantCulture, $"{date.Year}-{date.Month}"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{date.Year}-Q{(date.Month - 1) / 3}"),
    };

    private static List<PricePoint> Cap(List<PricePoint> points)
    {
        if (points.Count <= MaxPoints)
        {
            return points;
        }

        var step = (double)(points.Count - 1) / (MaxPoints - 1);
        return Enumerable.Range(0, MaxPoints).Select(i => points[(int)Math.Round(i * step)]).ToList();
    }
}

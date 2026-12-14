namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>Picks, from a stock's stored daily bars, the close on the last trading day at or before each fiscal year's end (and no more than ten days before it): the price the valuation range divides that year's earnings into.</summary>
public static class YearEndCloses
{
    public const int MaxDaysBefore = 10;

    /// <param name="yearEnds">The company's fiscal years.</param>
    /// <param name="bars">Its bars, oldest first: the date, the raw close and the currency it is quoted in.</param>
    public static IReadOnlyList<FunnelYearEndClose> Pick(IReadOnlyList<YearEnd> yearEnds, IReadOnlyList<(DateOnly Date, decimal Close, string Currency)> bars)
    {
        var result = new List<FunnelYearEndClose>();
        foreach (var (year, end) in yearEnds.OrderBy(y => y.FiscalYear))
        {
            int low = 0, high = bars.Count - 1, found = -1;
            while (low <= high)
            {
                var mid = (low + high) / 2;
                if (bars[mid].Date <= end)
                {
                    found = mid;
                    low = mid + 1;
                }
                else
                {
                    high = mid - 1;
                }
            }

            if (found >= 0 && end.DayNumber - bars[found].Date.DayNumber <= MaxDaysBefore && bars[found].Close > 0)
            {
                result.Add(new FunnelYearEndClose(year, bars[found].Date, bars[found].Close, bars[found].Currency));
            }
        }

        return result;
    }
}

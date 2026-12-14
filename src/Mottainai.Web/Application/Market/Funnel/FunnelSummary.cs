using System.Globalization;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>What a run records about itself besides its rows: how many companies stopped at each stage in each region, why the ones dropped for a rule or for data did, and how old the stored fundamentals and prices behind it were.</summary>
public static class FunnelSummary
{
    public const string NoRegion = "None";

    /// <summary>
    /// <c>stages</c>: stage → region → companies that stopped there (stage 5 is scored). <c>dropped</c>: "Data:no-price" or "Filter:dilution" → region → companies. Both in sorted keys, so the same run gives the same text.
    /// </summary>
    public static FunnelCounts Counts(IEnumerable<FunnelEvaluation> evaluations)
    {
        var stages = new SortedDictionary<string, SortedDictionary<string, int>>(StringComparer.Ordinal);
        var dropped = new SortedDictionary<string, SortedDictionary<string, int>>(StringComparer.Ordinal);
        foreach (var e in evaluations)
        {
            var region = e.Region?.ToString() ?? NoRegion;
            Add(stages, e.Stage.ToString(CultureInfo.InvariantCulture), region);
            if (e.Reason is { } reason)
            {
                Add(dropped, $"{reason}:{e.FailedRule}", region);
            }
        }

        return new FunnelCounts(stages, dropped);
    }

    /// <summary>The oldest and the newest of a date, per region: how fresh the data a run read was.</summary>
    public static SortedDictionary<string, RegionAsOf> AsOf(IEnumerable<(HomeRegion? Region, DateTimeOffset? At)> dates)
    {
        var result = new SortedDictionary<string, RegionAsOf>(StringComparer.Ordinal);
        foreach (var group in dates.Where(d => d.At is not null).GroupBy(d => d.Region?.ToString() ?? NoRegion, StringComparer.Ordinal))
        {
            result[group.Key] = new RegionAsOf(group.Min(d => d.At!.Value), group.Max(d => d.At!.Value));
        }

        return result;
    }

    private static void Add(SortedDictionary<string, SortedDictionary<string, int>> map, string key, string region)
    {
        if (!map.TryGetValue(key, out var byRegion))
        {
            map[key] = byRegion = new SortedDictionary<string, int>(StringComparer.Ordinal);
        }

        byRegion[region] = byRegion.GetValueOrDefault(region) + 1;
    }
}

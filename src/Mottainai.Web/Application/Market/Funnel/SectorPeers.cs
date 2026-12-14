namespace Mottainai.Web.Application.Market.Funnel;

/// <summary>
/// A metric's values grouped by sector, with the percentile within the sector and the fallback the design asks for: a sector with fewer than <c>MinPeers</c> companies that have the metric is ranked
/// against every company that has it, and says so (<c>peerLevel: all</c>).
/// </summary>
public sealed class SectorPeers
{
    private readonly Dictionary<string, PercentileRanker> _bySector;
    private readonly PercentileRanker _all;
    private readonly int _minPeers;

    public SectorPeers(IReadOnlyList<(string Sector, decimal Value)> values, bool higherIsBetter, int minPeers)
    {
        _minPeers = minPeers;
        _all = new PercentileRanker(values.Select(v => v.Value), higherIsBetter);
        _bySector = values.GroupBy(v => v.Sector, StringComparer.Ordinal).ToDictionary(g => g.Key, g => new PercentileRanker(g.Select(v => v.Value), higherIsBetter), StringComparer.Ordinal);
    }

    /// <summary>The percentile of a value within its sector, or within everyone when the sector is too small; <c>Level</c> says which.</summary>
    public (decimal Percentile, string Level) Rank(string sector, decimal value) =>
        _bySector.TryGetValue(sector, out var ranker) && ranker.Count >= _minPeers ? (ranker.Rank(value), "sector") : (_all.Rank(value), "all");
}

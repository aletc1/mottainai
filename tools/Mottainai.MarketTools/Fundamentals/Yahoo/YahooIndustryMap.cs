namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>
/// Yahoo's industry (and sector) labels to the taxonomy of the spike (<c>docs/fundamentals-drafts/yahoo-industry-map.json</c>). An industry label maps to an industry (its sector follows);
/// a label the map does not know falls back to the sector map, which gives the sector only.
/// </summary>
internal sealed class YahooIndustryMap
{
    public string Version { get; set; } = string.Empty;

    public List<Entry> Industries { get; set; } = [];

    public List<SectorEntry> Sectors { get; set; } = [];

    public sealed record Entry(string Label, string Industry);

    public sealed record SectorEntry(string Label, string Sector);

    public static YahooIndustryMap Load() => Drafts.Read<YahooIndustryMap>("yahoo-industry-map.json");

    public (string? Sector, string? Industry) Map(string? yahooSector, string? yahooIndustry, Taxonomy taxonomy)
    {
        if (yahooIndustry is not null && Industries.FirstOrDefault(i => string.Equals(i.Label, yahooIndustry, StringComparison.OrdinalIgnoreCase)) is { } industry)
        {
            return (taxonomy.SectorOf(industry.Industry), industry.Industry);
        }

        return yahooSector is not null && Sectors.FirstOrDefault(s => string.Equals(s.Label, yahooSector, StringComparison.OrdinalIgnoreCase)) is { } sector ? (sector.Sector, null) : (null, null);
    }
}

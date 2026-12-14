namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>
/// Yahoo's industry (and sector) labels to the taxonomy of the spike (<c>src/Mottainai.Web/Application/Market/Classification/yahoo-industry-map.json</c>, the file the application embeds). An industry label maps to an industry (its sector follows);
/// a label the map does not know falls back to the sector map, which gives the sector only.
/// </summary>
internal sealed class YahooIndustryMap
{
    public string Version { get; set; } = string.Empty;

    public List<Entry> Industries { get; set; } = [];

    public List<SectorEntry> Sectors { get; set; } = [];

    public sealed record Entry(string Label, string Industry);

    public sealed record SectorEntry(string Label, string Sector);

    /// <summary>The map the application embeds (the draft folder no longer holds it): measuring it measures exactly what runs.</summary>
    public static YahooIndustryMap Load() =>
        System.Text.Json.JsonSerializer.Deserialize<YahooIndustryMap>(
            File.ReadAllText(Path.Combine(ToolHost.RepositoryRoot(), "src", "Mottainai.Web", "Application", "Market", "Classification", "yahoo-industry-map.json")), Drafts.Json)
        ?? throw new InvalidOperationException("yahoo-industry-map.json is empty.");

    public (string? Sector, string? Industry) Map(string? yahooSector, string? yahooIndustry, Taxonomy taxonomy)
    {
        if (yahooIndustry is not null && Industries.FirstOrDefault(i => string.Equals(i.Label, yahooIndustry, StringComparison.OrdinalIgnoreCase)) is { } industry)
        {
            return (taxonomy.SectorOf(industry.Industry), industry.Industry);
        }

        return yahooSector is not null && Sectors.FirstOrDefault(s => string.Equals(s.Label, yahooSector, StringComparison.OrdinalIgnoreCase)) is { } sector ? (sector.Sector, null) : (null, null);
    }
}

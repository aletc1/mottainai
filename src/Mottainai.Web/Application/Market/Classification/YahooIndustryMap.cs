using System.Text.Json;

namespace Mottainai.Web.Application.Market.Classification;

/// <summary>
/// Yahoo's industry and sector labels to the taxonomy (embedded <c>yahoo-industry-map.json</c>): an industry label maps to an industry (its sector follows); a label the map does not know falls
/// back to the sector map, which gives the sector only. A <b>draft</b>, written from Yahoo's published list and measured by <c>probe-fundamentals taxonomy</c>.
/// </summary>
public sealed class YahooIndustryMap
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Dictionary<string, string> _industries;
    private readonly Dictionary<string, string> _sectors;

    private YahooIndustryMap(MapFile file)
    {
        _industries = file.Industries.ToDictionary(i => i.Label, i => i.Industry, StringComparer.OrdinalIgnoreCase);
        _sectors = file.Sectors.ToDictionary(s => s.Label, s => s.Sector, StringComparer.OrdinalIgnoreCase);
    }

    public static YahooIndustryMap Current { get; } = Load();

    public (string Sector, string? Industry)? Map(string? yahooSector, string? yahooIndustry, Taxonomy taxonomy)
    {
        if (yahooIndustry is not null && _industries.TryGetValue(yahooIndustry.Trim(), out var industry))
        {
            return (taxonomy.SectorOf(industry), industry);
        }

        return yahooSector is not null && _sectors.TryGetValue(yahooSector.Trim(), out var sector) ? (sector, null) : null;
    }

    public IEnumerable<string> IndustryKeys => _industries.Values;

    public IEnumerable<string> SectorKeys => _sectors.Values;

    private static YahooIndustryMap Load()
    {
        using var stream = typeof(YahooIndustryMap).Assembly.GetManifestResourceStream("yahoo-industry-map.json") ?? throw new InvalidOperationException("yahoo-industry-map.json is not embedded.");

        return new YahooIndustryMap(JsonSerializer.Deserialize<MapFile>(stream, Json) ?? throw new InvalidOperationException("yahoo-industry-map.json is empty."));
    }

    private sealed record MapFile(List<IndustryEntry> Industries, List<SectorEntry> Sectors);

    private sealed record IndustryEntry(string Label, string Industry);

    private sealed record SectorEntry(string Label, string Sector);
}

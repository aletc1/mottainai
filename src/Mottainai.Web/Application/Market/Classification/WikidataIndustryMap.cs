using System.Text.Json;

namespace Mottainai.Web.Application.Market.Classification;

/// <summary>
/// Wikidata's industry items (P452) to the taxonomy (embedded <c>wikidata-industry-map.json</c>): an item gives a sector and, when it is specific enough, an industry. Wikidata often states several
/// industries for one company, so the classifier votes across them (<see cref="InstrumentClassifier.FromWikidata"/>) instead of taking the first.
/// </summary>
public sealed class WikidataIndustryMap
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly Dictionary<string, Entry> _entries;

    private WikidataIndustryMap(IEnumerable<Entry> entries) => _entries = entries.GroupBy(e => e.Qid, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

    public static WikidataIndustryMap Current { get; } = Load();

    public int Count => _entries.Count;

    public (string Sector, string? Industry)? Map(string qid) => _entries.TryGetValue(qid, out var e) ? (e.Sector, e.Industry) : null;

    public static WikidataIndustryMap Parse(Stream json) =>
        new(JsonSerializer.Deserialize<MapFile>(json, Json)?.Entries ?? throw new InvalidOperationException("wikidata-industry-map.json is empty."));

    private static WikidataIndustryMap Load()
    {
        using var stream = typeof(WikidataIndustryMap).Assembly.GetManifestResourceStream("wikidata-industry-map.json") ?? throw new InvalidOperationException("wikidata-industry-map.json is not embedded.");

        return Parse(stream);
    }

    private sealed record MapFile(List<Entry> Entries);

    private sealed record Entry(string Qid, string Sector, string? Industry);
}

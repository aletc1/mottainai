using System.Text.Json;

namespace Mottainai.Web.Application.Market.Classification;

/// <summary>
/// The SEC's four-digit industry codes to the taxonomy (embedded <c>sic-map.json</c>): the narrowest range that contains a code wins, and a code with no range is unmapped and reported, never
/// guessed. SIC has no code for an internet platform, so a person's correction (or Yahoo's label, which ranks above it) is what fixes search and social media.
/// </summary>
public sealed class SicMap
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly List<Range> _ranges;

    private SicMap(List<Range> ranges) => _ranges = ranges;

    public static SicMap Current { get; } = Load();

    /// <summary>The industry of a SIC code, or null when no range holds it (or it is not a number).</summary>
    public string? IndustryOf(string? sic)
    {
        if (!int.TryParse(sic, out var code))
        {
            return null;
        }

        return _ranges.Where(r => code >= r.From && code <= r.To).OrderBy(r => r.To - r.From).Select(r => r.Industry).FirstOrDefault();
    }

    public IEnumerable<string> IndustryKeys => _ranges.Select(r => r.Industry);

    public static SicMap Parse(Stream json) =>
        new(JsonSerializer.Deserialize<MapFile>(json, Json)?.Ranges ?? throw new InvalidOperationException("sic-map.json is empty."));

    private static SicMap Load()
    {
        using var stream = typeof(SicMap).Assembly.GetManifestResourceStream("sic-map.json") ?? throw new InvalidOperationException("sic-map.json is not embedded.");

        return Parse(stream);
    }

    private sealed record MapFile(List<Range> Ranges);

    private sealed record Range(int From, int To, string Industry);
}

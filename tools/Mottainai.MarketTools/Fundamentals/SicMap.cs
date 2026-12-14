using System.Globalization;

namespace Mottainai.MarketTools.Fundamentals;

internal sealed class SicMap
{
    public List<SicRange> Ranges { get; set; } = [];

    /// <summary>The map the application embeds (it carries the INV-5 additions): measuring it measures exactly what runs.</summary>
    public static SicMap Load() =>
        System.Text.Json.JsonSerializer.Deserialize<SicMap>(
            File.ReadAllText(Path.Combine(ToolHost.RepositoryRoot(), "src", "Mottainai.Web", "Application", "Market", "Official", "sic-map.json")), Drafts.Json)
        ?? throw new InvalidOperationException("sic-map.json is empty.");

    /// <summary>The narrowest range that contains the code wins; null when no range does (an unmapped code is reported, never guessed).</summary>
    public string? Industry(string sic) =>
        int.TryParse(sic, NumberStyles.None, CultureInfo.InvariantCulture, out var code)
            ? Ranges.Where(r => code >= r.From && code <= r.To).OrderBy(r => r.To - r.From).FirstOrDefault()?.Industry
            : null;
}

using System.Globalization;

namespace Mottainai.MarketTools.Fundamentals;

internal sealed class SicMap
{
    public List<SicRange> Ranges { get; set; } = [];

    public static SicMap Load() => Drafts.Read<SicMap>("sic-map.json");

    /// <summary>The narrowest range that contains the code wins; null when no range does (an unmapped code is reported, never guessed).</summary>
    public string? Industry(string sic) =>
        int.TryParse(sic, NumberStyles.None, CultureInfo.InvariantCulture, out var code)
            ? Ranges.Where(r => code >= r.From && code <= r.To).OrderBy(r => r.To - r.From).FirstOrDefault()?.Industry
            : null;
}

internal sealed class SicRange
{
    public int From { get; set; }

    public int To { get; set; }

    public string Industry { get; set; } = string.Empty;
}

namespace Mottainai.MarketTools.Fundamentals;

internal sealed class FinnhubIndustryMap
{
    public List<FinnhubLabel> Labels { get; set; } = [];

    public static FinnhubIndustryMap Load() => Drafts.Read<FinnhubIndustryMap>("finnhub-industry-map.json");
}

internal sealed class FinnhubLabel
{
    public string Label { get; set; } = string.Empty;

    public string Sector { get; set; } = string.Empty;

    public string? Industry { get; set; }
}

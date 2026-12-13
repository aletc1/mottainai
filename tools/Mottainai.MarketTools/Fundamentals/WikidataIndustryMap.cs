namespace Mottainai.MarketTools.Fundamentals;

internal sealed class WikidataIndustryMap
{
    public List<WikidataIndustryEntry> Entries { get; set; } = [];

    public static WikidataIndustryMap Load() => Drafts.Read<WikidataIndustryMap>("wikidata-industry-map.json");
}

internal sealed class WikidataIndustryEntry
{
    public string Qid { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    public string Sector { get; set; } = string.Empty;

    public string? Industry { get; set; }
}

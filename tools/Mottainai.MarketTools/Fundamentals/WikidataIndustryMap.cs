namespace Mottainai.MarketTools.Fundamentals;

internal sealed class WikidataIndustryMap
{
    public List<WikidataIndustryEntry> Entries { get; set; } = [];

    public static WikidataIndustryMap Load() => Drafts.Read<WikidataIndustryMap>("wikidata-industry-map.json");
}

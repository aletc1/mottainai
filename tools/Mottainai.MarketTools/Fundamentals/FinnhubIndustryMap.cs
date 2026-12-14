namespace Mottainai.MarketTools.Fundamentals;

internal sealed class FinnhubIndustryMap
{
    public List<FinnhubLabel> Labels { get; set; } = [];

    public static FinnhubIndustryMap Load() => Drafts.Read<FinnhubIndustryMap>("finnhub-industry-map.json");
}

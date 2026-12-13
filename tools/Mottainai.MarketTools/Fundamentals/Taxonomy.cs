namespace Mottainai.MarketTools.Fundamentals;

internal sealed class Taxonomy
{
    public List<TaxonomySector> Sectors { get; set; } = [];

    public List<TaxonomyIndustry> Industries { get; set; } = [];

    public string SectorOf(string industry) => Industries.First(i => i.Code == industry).Sector;

    public string Funnel(string industry) => Industries.First(i => i.Code == industry).Funnel;
}

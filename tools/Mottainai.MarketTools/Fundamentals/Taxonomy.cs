namespace Mottainai.MarketTools.Fundamentals;

internal sealed class Taxonomy
{
    public List<TaxonomySector> Sectors { get; set; } = [];

    public List<TaxonomyIndustry> Industries { get; set; } = [];

    public string SectorOf(string industry) => Industries.First(i => i.Code == industry).Sector;

    public string Funnel(string industry) => Industries.First(i => i.Code == industry).Funnel;
}

internal sealed class TaxonomySector
{
    public string Code { get; set; } = string.Empty;

    public string Es { get; set; } = string.Empty;

    public string En { get; set; } = string.Empty;
}

internal sealed class TaxonomyIndustry
{
    public string Code { get; set; } = string.Empty;

    public string Sector { get; set; } = string.Empty;

    public string Es { get; set; } = string.Empty;

    public string En { get; set; } = string.Empty;

    public string Funnel { get; set; } = "included";
}

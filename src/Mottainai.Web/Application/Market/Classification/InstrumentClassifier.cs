using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Classification;

/// <summary>
/// Classification in order of precedence: a person's correction, then Yahoo's labels mapped to the taxonomy, then SIC (US filers, INV-5), then Wikidata (INV-5, Europe). Pure. An automatic result never replaces
/// a manual one, and never replaces a better-ranked automatic one; the same source refreshes its own row.
/// </summary>
public static class InstrumentClassifier
{
    public static ClassificationResult? FromYahoo(string? sector, string? industry, Taxonomy taxonomy, YahooIndustryMap map)
    {
        if (map.Map(sector, industry, taxonomy) is not { } mapped)
        {
            return null;
        }

        return new ClassificationResult(mapped.Sector, mapped.Industry, ClassificationOrigin.Yahoo, string.Join(" / ", new[] { sector, industry }.Where(s => !string.IsNullOrWhiteSpace(s))));
    }

    /// <summary>The SEC's industry code of a US filer in the taxonomy (INV-5). A code no range holds gives no classification.</summary>
    public static ClassificationResult? FromSic(string? sic, Taxonomy taxonomy, SicMap map)
    {
        if (map.IndustryOf(sic) is not { } industry || !taxonomy.IsIndustry(industry))
        {
            return null;
        }

        return new ClassificationResult(taxonomy.SectorOf(industry), industry, ClassificationOrigin.Sic, $"SIC {sic}");
    }

    /// <summary>Whether an automatic result may replace what is stored: never over a manual row, and only from a source of the same or better rank.</summary>
    public static bool MayReplace(ClassificationOrigin? stored, ClassificationOrigin incoming) =>
        stored is null || (stored != ClassificationOrigin.Manual && incoming != ClassificationOrigin.Manual && incoming <= stored);
}

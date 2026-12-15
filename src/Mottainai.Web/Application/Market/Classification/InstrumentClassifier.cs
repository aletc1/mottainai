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

    /// <summary>
    /// Wikidata's industries of a company (INV-5 part B), by vote: the sector most items agree on (a tie goes to the sector of an item that names an industry, then to the key that sorts first, so the
    /// answer never depends on the order Wikidata lists them in), and an industry only when at least two items agree on it inside that sector. One item alone gives a sector and no industry: Wikidata's own
    /// industry label is too coarse to show as a fact without a second opinion (the chain test of INV-3 measured 40 % for Europe), and Yahoo's label ranks above it anyway.
    /// </summary>
    public static ClassificationResult? FromWikidata(IEnumerable<string> qids, Taxonomy taxonomy, WikidataIndustryMap map)
    {
        var votes = qids.Distinct(StringComparer.Ordinal).Select(q => (Qid: q, Mapped: map.Map(q))).Where(x => x.Mapped is { } m && taxonomy.IsSector(m.Sector)).Select(x => (x.Qid, Mapped: x.Mapped!.Value)).ToList();
        if (votes.Count == 0)
        {
            return null;
        }

        var sector = votes.GroupBy(v => v.Mapped.Sector)
            .OrderByDescending(g => g.Count()).ThenByDescending(g => g.Any(v => v.Mapped.Industry is not null)).ThenBy(g => g.Key, StringComparer.Ordinal)
            .First().Key;
        var industry = votes.Where(v => v.Mapped.Sector == sector && v.Mapped.Industry is not null && taxonomy.IsIndustry(v.Mapped.Industry) && taxonomy.SectorOf(v.Mapped.Industry) == sector)
            .GroupBy(v => v.Mapped.Industry!).Where(g => g.Count() >= 2).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key).FirstOrDefault();

        return new ClassificationResult(sector, industry, ClassificationOrigin.Wikidata, $"Wikidata {votes.Count} item(s)");
    }

    /// <summary>Whether an automatic result may replace what is stored: never over a manual row, and only from a source of the same or better rank.</summary>
    public static bool MayReplace(ClassificationOrigin? stored, ClassificationOrigin incoming) =>
        stored is null || (stored != ClassificationOrigin.Manual && incoming != ClassificationOrigin.Manual && incoming <= stored);
}

using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market.Classification;

/// <summary>What the classifier decided: the keys, where they came from, and the source's own labels.</summary>
public sealed record ClassificationResult(string SectorKey, string? IndustryKey, ClassificationOrigin Origin, string? SourceLabel);

/// <summary>
/// Classification in order of precedence: a person's correction, then Yahoo's labels mapped to the taxonomy, then (later sessions) SIC and Wikidata. Pure. An automatic result never replaces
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

    /// <summary>Whether an automatic result may replace what is stored: never over a manual row, and only from a source of the same or better rank.</summary>
    public static bool MayReplace(ClassificationOrigin? stored, ClassificationOrigin incoming) =>
        stored is null || (stored != ClassificationOrigin.Manual && incoming != ClassificationOrigin.Manual && incoming <= stored);
}

using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market.Classification;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>Writes an instrument's sector and industry. An automatic pass never replaces a person's correction nor a better-ranked source; tracked EF, the caller saves.</summary>
public static class ClassificationStore
{
    /// <summary>Classifies from Yahoo's labels. Returns true when the stored classification changed (a new row, or another sector, industry or source).</summary>
    public static async Task<bool> ApplyYahooAsync(MottainaiDbContext db, Guid instrumentId, string? yahooSector, string? yahooIndustry, DateTimeOffset now, CancellationToken cancellationToken)
    {
        return await ApplyAsync(db, instrumentId, InstrumentClassifier.FromYahoo(yahooSector, yahooIndustry, Taxonomy.Current, YahooIndustryMap.Current), now, cancellationToken);
    }

    /// <summary>Classifies from the SEC's industry code (INV-5). It never replaces a person's correction nor Yahoo's label; it fills what has nothing and refreshes its own.</summary>
    public static async Task<bool> ApplySicAsync(MottainaiDbContext db, Guid instrumentId, string? sic, DateTimeOffset now, CancellationToken cancellationToken) =>
        await ApplyAsync(db, instrumentId, InstrumentClassifier.FromSic(sic, Taxonomy.Current, SicMap.Current), now, cancellationToken);

    /// <summary>Classifies from the industries Wikidata states (INV-5 part B), by vote. The lowest rank: it fills what nothing else has and refreshes its own.</summary>
    public static async Task<bool> ApplyWikidataAsync(MottainaiDbContext db, Guid instrumentId, IEnumerable<string> industryQids, DateTimeOffset now, CancellationToken cancellationToken) =>
        await ApplyAsync(db, instrumentId, InstrumentClassifier.FromWikidata(industryQids, Taxonomy.Current, WikidataIndustryMap.Current), now, cancellationToken);

    private static async Task<bool> ApplyAsync(MottainaiDbContext db, Guid instrumentId, ClassificationResult? result, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (result is null)
        {
            return false;
        }

        var stored = db.InstrumentClassifications.Local.FirstOrDefault(c => c.InstrumentId == instrumentId) ?? await db.InstrumentClassifications.FirstOrDefaultAsync(c => c.InstrumentId == instrumentId, cancellationToken);
        if (stored is null)
        {
            db.InstrumentClassifications.Add(new InstrumentClassification { InstrumentId = instrumentId, SectorKey = result.SectorKey, IndustryKey = result.IndustryKey, Origin = result.Origin, SourceLabel = Cut(result.SourceLabel), ClassifiedAt = now });

            return true;
        }

        if (!InstrumentClassifier.MayReplace(stored.Origin, result.Origin))
        {
            return false;
        }

        var changed = stored.SectorKey != result.SectorKey || stored.IndustryKey != result.IndustryKey || stored.Origin != result.Origin;
        (stored.SectorKey, stored.IndustryKey, stored.Origin, stored.SourceLabel) = (result.SectorKey, result.IndustryKey, result.Origin, Cut(result.SourceLabel));
        if (changed)
        {
            stored.ClassifiedAt = now;
        }

        return changed;
    }

    private static string? Cut(string? label) => label is { Length: > 220 } ? label[..220] : label;
}

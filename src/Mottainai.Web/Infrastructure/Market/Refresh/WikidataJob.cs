using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// The weekly classification of European stocks from Wikidata's industries (INV-5 part B), by ISIN in batches, after every other source: a stock a person, Yahoo or the SEC has classified is not asked
/// about, and a classification Wikidata gives never replaces one of those. The sector is a vote across the company's industry items; an industry only when two items agree (<c>InstrumentClassifier.FromWikidata</c>).
/// Counts and technical codes only in the logs; no ISIN, label or query.
/// </summary>
public sealed class WikidataJob(IServiceScopeFactory scopes, IWikidataIndustrySource source, TimeProvider clock, ILogger<WikidataJob> logger) : IMarketRefreshJob
{
    public const int BatchSize = 100;

    public const int MaxBatches = 60;

    private static readonly string[] Refusals = ["rate-limited", "unauthorised", "network", "timeout", "source-unavailable"];

    public MarketRunKind Kind => MarketRunKind.Wikidata;

    public async Task<JobResult> RunAsync(MarketRefreshRun run, CancellationToken cancellationToken)
    {
        List<(Guid Id, string Isin)> targets;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            var ranked = await db.InstrumentClassifications.AsNoTracking().Where(c => c.Origin != ClassificationOrigin.Wikidata).Select(c => c.InstrumentId).ToListAsync(cancellationToken);
            var rows = await db.MarketInstruments.AsNoTracking().Where(i => i.IsActive && i.AssetClass == AssetClass.Stock && i.Region == HomeRegion.Europe && i.Isin != null && !ranked.Contains(i.Id))
                .OrderBy(i => i.Key).Select(i => new { i.Id, i.Isin }).ToListAsync(cancellationToken);
            // The first MaxBatches batches are asked each week: a stock Wikidata does not know stays unclassified, so the slice moves on by a week's worth every Sunday and the whole list is covered over time.
            var all = rows.Select(r => (r.Id, r.Isin!)).ToList();
            var shift = all.Count == 0 ? 0 : (int)((long)DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).DayNumber / 7 % ((all.Count + BatchSize * MaxBatches - 1) / (BatchSize * MaxBatches)) * BatchSize * MaxBatches);
            targets = [.. all.Skip(shift), .. all.Take(shift)];
        }

        var (ok, failed, stopped) = (0, 0, (string?)null);
        foreach (var batch in targets.Chunk(BatchSize).Take(MaxBatches))
        {
            try
            {
                var found = await source.GetIndustriesAsync([.. batch.Select(b => b.Isin)], cancellationToken);
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
                var now = clock.GetUtcNow();
                foreach (var (id, isin) in batch)
                {
                    if (found.TryGetValue(isin, out var industries) && await ClassificationStore.ApplyWikidataAsync(db, id, industries, now, cancellationToken))
                    {
                        ok++;
                    }
                }

                await db.SaveChangesAsync(cancellationToken);
            }
            catch (MarketSourceException ex) when (Refusals.Contains(ex.Code))
            {
                stopped = ex.Code;
                break;
            }
            catch (MarketSourceException ex)
            {
                failed++;
                logger.WikidataBatchFailed(ex.Code);
            }
        }

        logger.WikidataPhase(run.Id, targets.Count, ok, failed);
        if (stopped is not null && ok == 0)
        {
            throw new MarketSourceException(MarketSources.WikidataQuery, stopped);
        }

        return new JobResult(targets.Count, ok, failed, Math.Max(0, targets.Count - ok - failed));
    }
}

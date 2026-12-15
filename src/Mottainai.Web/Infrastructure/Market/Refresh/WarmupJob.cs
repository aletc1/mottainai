using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// The nightly warm-up of the most popular instruments (<c>Market:WarmupCount</c>): symbol and history, quote, profile, description and dividend figures, so the pages people open most
/// are ready. Each step is the same single-flight on-demand load, and skips what is fresh. It stops after ten failures in a row (a source that is down is not asked 200 times).
/// </summary>
public sealed class WarmupJob(IServiceScopeFactory scopes, InstrumentDataLoader loader, IOptions<MarketOptions> options, TimeProvider clock, ILogger<WarmupJob> logger) : IMarketRefreshJob
{
    private const int MaxConsecutiveFailures = 10;

    public MarketRunKind Kind => MarketRunKind.Warmup;

    public async Task<JobResult> RunAsync(MarketRefreshRun run, CancellationToken cancellationToken)
    {
        List<Guid> ids;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            ids = await db.MarketInstruments.Where(i => i.IsActive && i.PopularityRank != null && i.AssetClass != AssetClass.Cash && i.AssetClass != AssetClass.Other)
                .OrderBy(i => i.PopularityRank).Take(options.Value.WarmupCount).Select(i => i.Id).ToListAsync(cancellationToken);
        }

        int ok = 0, failed = 0, consecutive = 0;
        foreach (var id in ids)
        {
            var codes = new[]
            {
                await loader.EnsureHistoryAsync(id, cancellationToken),
                await loader.EnsureQuoteAsync(id, cancellationToken),
                await loader.EnsureProfileAsync(id, cancellationToken),
                await loader.EnsureDescriptionAsync(id, cancellationToken),
                await loader.EnsureDividendStatsAsync(id, cancellationToken),
            };

            // The profile and the description are optional (a key may be missing, a page may not exist): only the price data decides.
            if (codes[0] is null && codes[1] is null)
            {
                ok++;
                consecutive = 0;
            }
            else
            {
                failed++;
                if (++consecutive >= MaxConsecutiveFailures)
                {
                    break;
                }
            }
        }

        var (historyTotal, historyOk, historyFailed) = await WarmHistoryForChecksAsync(cancellationToken);

        return new JobResult(ids.Count + historyTotal, ok + historyOk, failed + historyFailed, ids.Count - ok - failed);
    }

    /// <summary>
    /// INV-7: the daily history the checks need (the price-to-earnings average, the fall, the volatility, the 12-month moves) is loaded on demand only, so a bounded number of the stocks that most need it are loaded here: the best of the global and of each
    /// regional "En el foco" list of the latest weekly run first, then the best ranked, skipping those whose history is already current. The same single-flight load as the page, at the Yahoo lane's pace, and nothing at all when the personal-use switch is off.
    /// </summary>
    private async Task<(int Total, int Ok, int Failed)> WarmHistoryForChecksAsync(CancellationToken cancellationToken)
    {
        var limit = options.Value.Checks.HistoryWarmupPerRun;
        if (limit <= 0 || !options.Value.AllowPersonalUseSources)
        {
            return (0, 0, 0);
        }

        List<Guid> candidates;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            var run = await db.FunnelRuns.AsNoTracking().OrderByDescending(r => r.AsOf).ThenByDescending(r => r.Id).FirstOrDefaultAsync(cancellationToken);
            if (run is null)
            {
                return (0, 0, 0);
            }

            var p = FunnelReader.ParametersOf(run);
            var companies = await FunnelReader.CompaniesAsync(db, run.Id, cancellationToken);
            var focus = new List<Guid>();
            foreach (var scopeOfList in new[] { FocusScope.ForGlobal }.Concat(p.RankedRegions.Order().Select(FocusScope.ForRegion)))
            {
                focus.AddRange(FocusLists.Build(companies, scopeOfList, p).Items.Select(i => i.InstrumentId));
            }

            var ranked = companies.Where(c => c.GlobalRank is not null).OrderBy(c => c.GlobalRank).ThenBy(c => c.Key, StringComparer.Ordinal).Select(c => c.InstrumentId);
            var ordered = focus.Concat(ranked).Distinct().ToList();

            // Skip the ones whose newest bar is recent: the loader would skip them too, but there is no point in counting them against the limit.
            var recent = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(-5);
            var current = (await db.MarketDailyBars.AsNoTracking().Where(b => ordered.Contains(b.InstrumentId)).GroupBy(b => b.InstrumentId).Select(g => new { Id = g.Key, Last = g.Max(b => b.BarDate) }).ToListAsync(cancellationToken))
                .Where(x => x.Last >= recent).Select(x => x.Id).ToHashSet();
            candidates = [.. ordered.Where(id => !current.Contains(id)).Take(limit)];
        }

        int ok = 0, failed = 0, consecutive = 0;
        foreach (var id in candidates)
        {
            if (await loader.EnsureHistoryAsync(id, cancellationToken) is null)
            {
                ok++;
                consecutive = 0;
            }
            else
            {
                failed++;
                if (++consecutive >= MaxConsecutiveFailures)
                {
                    break;
                }
            }
        }

        logger.ChecksWarmup(candidates.Count, ok, failed);

        return (candidates.Count, ok, failed);
    }
}

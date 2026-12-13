using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// The nightly warm-up of the most popular instruments (<c>Market:WarmupCount</c>): symbol and history, quote, profile, description and dividend figures, so the pages people open most
/// are ready. Each step is the same single-flight on-demand load, and skips what is fresh. It stops after ten failures in a row (a source that is down is not asked 200 times).
/// </summary>
public sealed class WarmupJob(IServiceScopeFactory scopes, InstrumentDataLoader loader, IOptions<MarketOptions> options) : IMarketRefreshJob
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

        return new JobResult(ids.Count, ok, failed, ids.Count - ok - failed);
    }
}

using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Weekly: gives every stock the LEI of its issuer from GLEIF's ISIN to LEI file, which is how INV-6 treats the share classes of one company as one. A LEI a person set is never replaced. A stock
/// the file does not know keeps what it has. Its own run kind so a GLEIF failure never blocks the fundamentals.
/// </summary>
public sealed class GleifJob(IServiceScopeFactory scopes, IIssuerLeiSource source, TimeProvider clock) : IMarketRefreshJob
{
    public MarketRunKind Kind => MarketRunKind.Gleif;

    public async Task<JobResult> RunAsync(MarketRefreshRun run, CancellationToken cancellationToken)
    {
        HashSet<string> isins;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            isins = [.. await db.MarketInstruments.Where(i => i.IsActive && i.AssetClass == AssetClass.Stock && i.Isin != null).Select(i => i.Isin!).ToListAsync(cancellationToken)];
        }

        var leis = await source.GetLeisAsync(isins, cancellationToken);
        var (changed, kept) = (0, 0);
        foreach (var batch in leis.Chunk(500))
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            var wanted = batch.Select(b => b.Key).ToList();
            var instruments = await db.MarketInstruments.Where(i => i.Isin != null && wanted.Contains(i.Isin) && i.AssetClass == AssetClass.Stock).ToListAsync(cancellationToken);
            foreach (var instrument in instruments)
            {
                var lei = leis[instrument.Isin!];
                if (instrument.IssuerOrigin == IssuerOrigin.Manual || instrument.IssuerLei == lei)
                {
                    kept++;
                    continue;
                }

                (instrument.IssuerLei, instrument.IssuerOrigin, instrument.UpdatedAt) = (lei, IssuerOrigin.Gleif, clock.GetUtcNow());
                changed++;
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        return new JobResult(isins.Count, changed, 0, isins.Count - changed);
    }
}

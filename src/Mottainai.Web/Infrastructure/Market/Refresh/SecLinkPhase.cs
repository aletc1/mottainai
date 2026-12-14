using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Ties US stocks to the companies whose accounts they read (INV-5) and classifies them from the company's industry code. The tie is the normalised ticker (the stock's Yahoo symbol against the SEC's
/// tickers), and, for a stock with no Yahoo symbol, the ticker of its OpenFIGI listing on a US exchange (bounded per night). A ticker two companies share ties nothing; a person's tie is never
/// replaced. Nothing is created: a company with no instrument stays unranked (decision 8).
/// </summary>
public sealed class SecLinkPhase(IServiceScopeFactory scopes, ISymbolResolver figi, IOptions<MarketOptions> options, TimeProvider clock)
{
    private const int Batch = 500;

    public async Task<PhaseResult> RunAsync(DateTimeOffset deadline, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();

        var byTicker = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var ambiguous = new HashSet<string>(StringComparer.Ordinal);
        foreach (var company in await db.OfficialCompanies.AsNoTracking().Where(c => c.Source == MarketSources.Sec && c.InUniverse).Select(c => new { c.Id, c.Tickers }).ToListAsync(cancellationToken))
        {
            foreach (var ticker in company.Tickers)
            {
                if (!byTicker.TryAdd(ticker, company.Id) && byTicker[ticker] != company.Id)
                {
                    ambiguous.Add(ticker);
                }
            }
        }

        foreach (var ticker in ambiguous)
        {
            byTicker.Remove(ticker);
        }

        var unlinked = await db.MarketInstruments.Where(i => i.IsActive && i.AssetClass == AssetClass.Stock && i.Region == HomeRegion.US && i.OfficialCompanyId == null).ToListAsync(cancellationToken);
        var symbols = (await db.InstrumentSymbols.AsNoTracking().Where(s => s.Provider == MarketSources.Yahoo).Select(s => new { s.InstrumentId, s.Symbol }).ToListAsync(cancellationToken)).ToDictionary(s => s.InstrumentId, s => s.Symbol);
        var linked = 0;
        var withoutSymbol = new List<MarketInstrument>();
        foreach (var instrument in unlinked)
        {
            if (symbols.TryGetValue(instrument.Id, out var symbol))
            {
                if (byTicker.TryGetValue(TickerNormaliser.Normalise(symbol), out var company))
                {
                    (instrument.OfficialCompanyId, instrument.OfficialLinkOrigin, instrument.UpdatedAt) = (company, OfficialLinkOrigin.Ticker, now);
                    linked++;
                }
            }
            else if (instrument.Isin is { Length: 12 })
            {
                withoutSymbol.Add(instrument);
            }
        }

        var figiTried = 0;
        var figiBatch = withoutSymbol.OrderBy(i => i.Key, StringComparer.Ordinal).Take(options.Value.Sec.FigiLinksPerRun).ToList();
        try
        {
            if (figiBatch.Count > 0 && clock.GetUtcNow() < deadline)
            {
                var listings = await figi.ResolveIsinsAsync([.. figiBatch.Select(i => i.Isin!)], cancellationToken);
                for (var i = 0; i < figiBatch.Count && i < listings.Count; i++)
                {
                    figiTried++;
                    // The composite US listing of an ordinary share: the ticker the SEC knows it by.
                    var ticker = listings[i].FirstOrDefault(l => l.ExchCode == "US" && string.Equals(l.SecurityType, "Common Stock", StringComparison.OrdinalIgnoreCase))?.Ticker;
                    if (ticker is not null && byTicker.TryGetValue(TickerNormaliser.Normalise(ticker), out var company))
                    {
                        (figiBatch[i].OfficialCompanyId, figiBatch[i].OfficialLinkOrigin, figiBatch[i].UpdatedAt) = (company, OfficialLinkOrigin.Figi, now);
                        linked++;
                    }
                }
            }
        }
        catch (MarketSourceException)
        {
            // OpenFIGI refusing is not the SEC run's failure: what was linked by ticker is kept.
        }

        await db.SaveChangesAsync(cancellationToken);

        return new PhaseResult(unlinked.Count, linked, 0);
    }

    /// <summary>Gives each linked stock the sector and industry of its company's SIC, where nothing better is known.</summary>
    public async Task<PhaseResult> ClassifyAsync(DateTimeOffset deadline, CancellationToken cancellationToken)
    {
        List<(Guid Id, Guid Company)> linked;
        Dictionary<Guid, string> sics;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            linked = [.. (await db.MarketInstruments.AsNoTracking().Where(i => i.IsActive && i.OfficialCompanyId != null).OrderBy(i => i.Key).Select(i => new { i.Id, Company = i.OfficialCompanyId!.Value }).ToListAsync(cancellationToken)).Select(i => (i.Id, i.Company))];
            sics = await db.OfficialCompanies.AsNoTracking().Where(c => c.Sic != null).ToDictionaryAsync(c => c.Id, c => c.Sic!, cancellationToken);
        }

        var changed = 0;
        foreach (var batch in linked.Where(l => sics.ContainsKey(l.Company)).Chunk(Batch))
        {
            if (clock.GetUtcNow() >= deadline)
            {
                return new PhaseResult(linked.Count, changed, 0, "time-budget");
            }

            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            var now = clock.GetUtcNow();
            foreach (var (id, company) in batch)
            {
                if (await ClassificationStore.ApplySicAsync(db, id, sics[company], now, cancellationToken))
                {
                    changed++;
                }
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        return new PhaseResult(linked.Count, changed, 0);
    }
}

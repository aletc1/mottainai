using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// The first phase of the nightly fundamentals run: a stock is priced on its <b>home line</b>. A stock with no Yahoo symbol gets one (OpenFIGI's listings of the ISIN, the home exchange first, each
/// candidate checked with a batched quote so a symbol Yahoo does not know is skipped); a stock whose symbol came from OpenFIGI earlier but sits on another line (the German one) is moved to its home
/// line when that answers, which resets the series stored under the old symbol. A curated or manual symbol is never touched. The batched quote also gives the market cap, so the stock enters the
/// universe check in the same pass. Bounded per night; a stock that finds no symbol is left alone for the failure back-off.
/// </summary>
public sealed class HomeSymbolPhase(IServiceScopeFactory scopes, ISymbolResolver figi, IMarketDataProvider provider, IOptions<MarketOptions> options, TimeProvider clock)
{
    private const string YahooProvider = "yahoo";
    private const int Rounds = 3;
    private const int Chunk = 50;

    private sealed record Target(Guid Id, string Isin, string? HomeMic, string? CurrentSymbol);

    public async Task<PhaseResult> RunAsync(DateTimeOffset deadline, CancellationToken cancellationToken)
    {
        var o = options.Value;
        List<Target> missing;
        List<Target> moving;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            var now = clock.GetUtcNow();
            missing = await MissingAsync(db, o, now, cancellationToken);
            moving = await MovingAsync(db, o, cancellationToken);
        }

        var total = missing.Count + moving.Count;
        var (ok, failed, consecutive) = (0, 0, 0);
        foreach (var (targets, migration) in new[] { (missing, false), (moving, true) })
        {
            foreach (var batch in targets.Chunk(100))
            {
                if (clock.GetUtcNow() >= deadline)
                {
                    return new PhaseResult(total, ok, failed, "time-budget");
                }

                try
                {
                    var (done, notDone) = await ResolveAsync(batch, migration, cancellationToken);
                    (ok, failed) = (ok + done, failed + notDone);
                }
                catch (MarketSourceException ex) when (ex.Code is "rate-limited" or "personal-use-disabled" or "network")
                {
                    return new PhaseResult(total, ok, failed, ex.Code);
                }
                catch (MarketSourceException ex)
                {
                    // OpenFIGI or Yahoo failing on this batch (a timeout, a changed answer) does not end the night: three in a row is the source being down.
                    failed += batch.Length;
                    if (++consecutive >= 3)
                    {
                        return new PhaseResult(total, ok, failed, ex.Code);
                    }

                    continue;
                }

                consecutive = 0;
            }
        }

        return new PhaseResult(total, ok, failed);
    }

    private static async Task<List<Target>> MissingAsync(MottainaiDbContext db, MarketOptions o, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var since = now - o.Fundamentals.FailureBackoff;
        var regions = o.Fundamentals.Regions;
        var query = db.MarketInstruments.Where(i => i.IsActive && i.AssetClass == AssetClass.Stock && i.Isin != null && i.HomeMic != null
            && !db.InstrumentSymbols.Any(s => s.InstrumentId == i.Id && s.Provider == YahooProvider));
        if (regions.Length > 0)
        {
            query = query.Where(i => i.Region != null && regions.Contains(i.Region.Value));
        }

        // Never tried first, then the one tried longest ago; one tried within the back-off is left alone.
        var ranked = await (from i in query
                            join s in db.FundamentalSnapshots.Where(s => s.Source == MarketSources.YahooFundamentals) on i.Id equals s.InstrumentId into snapshots
                            from s in snapshots.DefaultIfEmpty()
                            where s == null || s.LastAttemptAt == null || s.LastAttemptAt < since
                            orderby s == null || s.LastAttemptAt == null ? 0 : 1, s.LastAttemptAt
                            select new Target(i.Id, i.Isin!, i.HomeMic, null)).Take(o.Fundamentals.SymbolsPerRun).ToListAsync(cancellationToken);

        return ranked;
    }

    private static async Task<List<Target>> MovingAsync(MottainaiDbContext db, MarketOptions o, CancellationToken cancellationToken)
    {
        var table = o.HomeMarketTable();
        var regions = o.Fundamentals.Regions;
        var query = db.MarketInstruments.Where(i => i.IsActive && i.AssetClass == AssetClass.Stock && i.Isin != null && i.HomeMic != null);
        if (regions.Length > 0)
        {
            query = query.Where(i => i.Region != null && regions.Contains(i.Region.Value));
        }

        // The suffix test is in memory (it is not SQL); only symbols that came from OpenFIGI are candidates, and the one looked at longest ago goes first.
        var rows = await (from i in query
                          join s in db.InstrumentSymbols.Where(s => s.Provider == YahooProvider && s.Origin == SymbolOrigin.Figi) on i.Id equals s.InstrumentId
                          select new { i.Id, i.Isin, i.HomeMic, s.Symbol, s.VerifiedAt }).ToListAsync(cancellationToken);

        return [.. rows.Where(r => table.TryGetValue(r.HomeMic!, out var home) && !HomeLine.IsOnHomeLine(r.Symbol, home))
            .OrderBy(r => r.VerifiedAt ?? DateTimeOffset.MinValue).Take(o.Fundamentals.SymbolMigrationsPerRun)
            .Select(r => new Target(r.Id, r.Isin!, r.HomeMic, r.Symbol))];
    }

    private async Task<(int Ok, int Failed)> ResolveAsync(Target[] batch, bool migration, CancellationToken cancellationToken)
    {
        var table = options.Value.HomeMarketTable();
        var resolved = await figi.ResolveIsinsAsync([.. batch.Select(t => t.Isin)], cancellationToken);
        var pending = new List<(Target Target, IReadOnlyList<FigiListing> Listings, Queue<string> Candidates)>();
        for (var i = 0; i < batch.Length; i++)
        {
            var target = batch[i];
            var listings = resolved[i];
            var home = target.HomeMic is { } mic && table.TryGetValue(mic, out var market) ? market : null;
            var candidates = YahooSymbolMapper.Candidates(listings, target.Isin, home)
                .Where(c => !migration || (home is not null && HomeLine.IsOnHomeLine(c, home)));
            pending.Add((target, listings, new Queue<string>(candidates)));
        }

        var found = new Dictionary<Guid, (string Symbol, QuoteSnapshot Quote, FigiListing? Listing)>();
        for (var round = 0; round < Rounds; round++)
        {
            var asking = pending.Where(p => !found.ContainsKey(p.Target.Id) && p.Candidates.Count > 0).ToList();
            if (asking.Count == 0)
            {
                break;
            }

            var next = asking.ToDictionary(p => p.Target.Id, p => p.Candidates.Dequeue());
            var quotes = new Dictionary<string, QuoteSnapshot>(StringComparer.OrdinalIgnoreCase);
            foreach (var chunk in next.Values.Distinct(StringComparer.OrdinalIgnoreCase).Chunk(Chunk))
            {
                foreach (var quote in await provider.GetQuotesAsync(chunk, cancellationToken))
                {
                    quotes[quote.Symbol] = quote;
                }
            }

            foreach (var p in asking)
            {
                var symbol = next[p.Target.Id];
                if (quotes.TryGetValue(symbol, out var quote))
                {
                    var listing = p.Listings.FirstOrDefault(l => string.Equals(YahooSymbolMapper.ToYahoo(l.Ticker, l.ExchCode), symbol, StringComparison.OrdinalIgnoreCase));
                    found[p.Target.Id] = (symbol, quote, listing);
                }
            }
        }

        var (ok, failed) = (0, 0);
        foreach (var target in batch)
        {
            if (found.TryGetValue(target.Id, out var hit) && !string.Equals(hit.Symbol, target.CurrentSymbol, StringComparison.OrdinalIgnoreCase))
            {
                if (await StoreAsync(target, hit.Symbol, hit.Quote, hit.Listing, cancellationToken))
                {
                    ok++;
                }
                else
                {
                    failed++;
                }
            }
            else
            {
                failed++;
                await RecordMissAsync(target, cancellationToken);
            }
        }

        return (ok, failed);
    }

    private async Task<bool> StoreAsync(Target target, string symbol, QuoteSnapshot quote, FigiListing? listing, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var now = clock.GetUtcNow();
        var instrument = await db.MarketInstruments.FirstOrDefaultAsync(i => i.Id == target.Id, cancellationToken);
        if (instrument is null)
        {
            return false;
        }

        var row = await db.InstrumentSymbols.FirstOrDefaultAsync(s => s.InstrumentId == target.Id && s.Provider == YahooProvider, cancellationToken);
        if (row is null)
        {
            db.InstrumentSymbols.Add(new InstrumentSymbol { InstrumentId = target.Id, Provider = YahooProvider, Symbol = symbol, ExchangeCode = listing?.ExchCode, Origin = SymbolOrigin.Figi, VerifiedAt = now });
            instrument.Venue ??= YahooSymbolMapper.VenueOf(symbol);
        }
        else if (row.Origin == SymbolOrigin.Figi && target.CurrentSymbol is not null && string.Equals(row.Symbol, target.CurrentSymbol, StringComparison.Ordinal))
        {
            // Only the symbol this run saw is replaced: one a person set in the meantime is left as it is.
            await InstrumentSeries.ResetAsync(db, instrument, symbol, cancellationToken);
            (row.Symbol, row.ExchangeCode, row.VerifiedAt) = (symbol, listing?.ExchCode, now);
        }
        else
        {
            return false;
        }

        instrument.SecurityType ??= listing?.SecurityType;
        if (instrument.Isin?.StartsWith("US", StringComparison.OrdinalIgnoreCase) == true && !symbol.Contains('.', StringComparison.Ordinal))
        {
            instrument.DisplayTicker = symbol;
        }

        instrument.UpdatedAt = now;
        if (quote is { MarketCap: { } cap, Currency: { } currency })
        {
            var rates = await LatestFxRates.LoadAsync(db, now, cancellationToken);
            await FundamentalsStore.ApplyMarketCapAsync(db, target.Id, MarketSources.YahooFundamentals, cap, currency, MarketCaps.ToEur(cap, currency, rates), now, cancellationToken, quote.Price);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);

            return true;
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            // The on-demand loader on another replica stored a symbol first: its answer stands.
            return false;
        }
    }

    private async Task RecordMissAsync(Target target, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var now = clock.GetUtcNow();
        if (target.CurrentSymbol is null)
        {
            await FundamentalsStore.RecordFailureAsync(db, target.Id, MarketSources.YahooFundamentals, "symbol-not-found", now, cancellationToken);
        }
        else if (await db.InstrumentSymbols.FirstOrDefaultAsync(s => s.InstrumentId == target.Id && s.Provider == YahooProvider, cancellationToken) is { } row)
        {
            // A line that was looked at and kept: it goes to the back of the queue instead of being asked again every night.
            row.VerifiedAt = now;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            // Another replica recorded the same miss first.
        }
    }
}

using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market.Catalogue;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Fetches what one instrument needs when somebody looks at it, instead of refreshing the whole catalogue: the full daily history (once, then only gaps), the quote (only while its market is
/// open and the stored one is older than the TTL), today's 1-minute bars (only while the market is open, never in advance), the profile, the description and the dividend figures. Every fetch
/// is single-flight per instrument, so concurrent requests share one call. A source that fails is not an exception: the method returns its technical code and the page shows the stored data
/// with its date.
/// </summary>
public sealed class InstrumentDataLoader(
    IServiceScopeFactory scopes,
    IMarketDataProvider provider,
    ISymbolResolver figi,
    IEnumerable<ICompanyProfileSource> profileSources,
    IAssetDescriptionSource wikipedia,
    IFundamentalsSource fundamentals,
    ExchangeCalendar calendar,
    MarketSeed seed,
    IOptions<MarketOptions> options,
    TimeProvider clock,
    ICheckRecomputer? checks = null) : IInstrumentDataLoader
{
    private const string YahooProvider = "yahoo";
    private static readonly TimeSpan HistoryRetryAfter = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan DividendStatsMaxAge = TimeSpan.FromHours(24);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly SingleFlight<(string What, Guid Id), string?> _flight = new();
    private readonly SingleFlight<Guid, IntradayData?> _intradayFlight = new();

    public Task<string?> EnsureHistoryAsync(Guid instrumentId, CancellationToken cancellationToken) =>
        _flight.RunAsync(("history", instrumentId), () => GuardAsync("history", () => HistoryAsync(instrumentId))).WaitAsync(cancellationToken);

    public Task<string?> EnsureQuoteAsync(Guid instrumentId, CancellationToken cancellationToken) =>
        _flight.RunAsync(("quote", instrumentId), () => GuardAsync("quote", () => QuoteAsync(instrumentId))).WaitAsync(cancellationToken);

    public Task<string?> EnsureProfileAsync(Guid instrumentId, CancellationToken cancellationToken) =>
        _flight.RunAsync(("profile", instrumentId), () => GuardAsync("profile", () => ProfileAsync(instrumentId))).WaitAsync(cancellationToken);

    public Task<string?> EnsureDescriptionAsync(Guid instrumentId, CancellationToken cancellationToken) =>
        _flight.RunAsync(("description", instrumentId), () => GuardAsync("description", () => DescriptionAsync(instrumentId))).WaitAsync(cancellationToken);

    public Task<string?> EnsureDividendStatsAsync(Guid instrumentId, CancellationToken cancellationToken) =>
        _flight.RunAsync(("dividends", instrumentId), () => GuardAsync("dividends", () => DividendStatsAsync(instrumentId))).WaitAsync(cancellationToken);

    public Task<string?> EnsureFundamentalsAsync(Guid instrumentId, CancellationToken cancellationToken) =>
        _flight.RunAsync(("fundamentals", instrumentId), () => GuardAsync("fundamentals", () => FundamentalsAsync(instrumentId))).WaitAsync(cancellationToken);

    /// <summary>Today's bars while the market is open (cached for <c>Market:IntradayTtl</c>), otherwise the last cached session. Nothing is fetched for a closed market.</summary>
    public Task<IntradayData?> GetIntradayAsync(Guid instrumentId, CancellationToken cancellationToken) =>
        _intradayFlight.RunAsync(instrumentId, () => IntradayAsync(instrumentId)).WaitAsync(cancellationToken);

    private static async Task<string?> GuardAsync(string what, Func<Task> work)
    {
        try
        {
            await work();
            MarketMetrics.Loaded(what, null);

            return null;
        }
        catch (MarketSourceException ex)
        {
            MarketMetrics.Loaded(what, ex.Code);

            return ex.Code;
        }
    }

    private static readonly TimeSpan UnknownVenueQuoteMaxAge = TimeSpan.FromHours(24);

    private static DateOnly PreviousWeekday(DateTimeOffset now)
    {
        var date = DateOnly.FromDateTime(now.UtcDateTime).AddDays(-1);
        while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            date = date.AddDays(-1);
        }

        return date;
    }

    private async Task HistoryAsync(Guid id)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var instrument = await db.MarketInstruments.FindAsync(id) ?? throw new MarketSourceException("market", "not-found");
        if (!AssetPageBlocks.HasPrice(instrument.AssetClass))
        {
            return;
        }

        var now = clock.GetUtcNow();
        var last = await db.MarketDailyBars.Where(b => b.InstrumentId == id).OrderByDescending(b => b.BarDate).Select(b => new { b.BarDate, b.FetchedAt }).FirstOrDefaultAsync();
        if (last is not null)
        {
            // Not again within half an hour (the source may simply not have the day's bar yet), and only when a session has closed since the last bar.
            // A line whose exchange has no calendar (Brussels, Lisbon, Vienna...) has no end-of-day window either: the last weekday stands in for "a session has closed".
            var expected = instrument.Venue is { } venue && calendar.Venues.Contains(venue) ? calendar.LastCompletedSessionDate(venue, now) : PreviousWeekday(now);
            if (now - last.FetchedAt < HistoryRetryAfter || last.BarDate >= expected)
            {
                return;
            }
        }

        var (symbol, fetched) = await FetchHistoryAsync(db, instrument);
        // The bar of a session still running carries the live price as its close and would be kept as if final (nothing refetches a day that "has a bar"): the end-of-day job writes it once the session closed.
        var venueOf = instrument.Venue ?? YahooSymbolMapper.VenueOf(symbol);
        var history = venueOf is not null && calendar.Venues.Contains(venueOf)
            ? fetched with { Bars = [.. fetched.Bars.Where(b => b.Date <= calendar.LastCompletedSessionDate(venueOf, now))] }
            : fetched;
        await MarketStore.ApplyHistoryAsync(db, id, history, now, CancellationToken.None);
        await MarketStore.RecomputeRiskAsync(db, id, history.Bars, history.Currency, now, CancellationToken.None);
        instrument.Currency ??= history.Currency;
        instrument.Venue ??= YahooSymbolMapper.VenueOf(symbol);
        await db.SaveChangesAsync();

        // The history is what the checks of a stock read (the price-to-earnings average, the fall, the volatility, the 12-month moves): they are recomputed now, not at tonight's run.
        if (checks is not null && instrument.AssetClass == AssetClass.Stock)
        {
            await checks.RecomputeAsync(id, CancellationToken.None);
        }
    }

    /// <summary>The stored symbol, or the OpenFIGI listings of the ISIN tried one after the other: a listing whose Yahoo symbol does not exist (not found) is skipped and the one that works is remembered.</summary>
    private async Task<(string Symbol, DailyHistory History)> FetchHistoryAsync(MottainaiDbContext db, MarketInstrument instrument)
    {
        var stored = await db.InstrumentSymbols.FirstOrDefaultAsync(s => s.InstrumentId == instrument.Id && s.Provider == YahooProvider);
        if (stored is not null)
        {
            return (stored.Symbol, await provider.GetDailyHistoryAsync(stored.Symbol, CancellationToken.None));
        }

        if (instrument.Isin is null)
        {
            throw new MarketSourceException(YahooProvider, "symbol-not-found");
        }

        var resolved = await figi.ResolveIsinsAsync([instrument.Isin], CancellationToken.None);
        IReadOnlyList<FigiListing> listings = resolved.Count > 0 ? resolved[0] : [];
        foreach (var candidate in YahooSymbolMapper.Candidates(listings, instrument.Isin, HomeMarketOf(instrument)))
        {
            DailyHistory history;
            try
            {
                history = await provider.GetDailyHistoryAsync(candidate, CancellationToken.None);
            }
            catch (MarketSourceException ex) when (ex.Code == "not-found")
            {
                continue;
            }

            var chosen = listings.FirstOrDefault(l => string.Equals(YahooSymbolMapper.ToYahoo(l.Ticker, l.ExchCode), candidate, StringComparison.OrdinalIgnoreCase));
            db.InstrumentSymbols.Add(new InstrumentSymbol { InstrumentId = instrument.Id, Provider = YahooProvider, Symbol = candidate, ExchangeCode = chosen?.ExchCode, Origin = SymbolOrigin.Figi, VerifiedAt = clock.GetUtcNow() });
            instrument.SecurityType ??= chosen?.SecurityType;
            // The US ticker is the symbol with no suffix: it is what the card shows for a US stock.
            if (instrument.Isin.StartsWith("US", StringComparison.OrdinalIgnoreCase) && !candidate.Contains('.', StringComparison.Ordinal))
            {
                instrument.DisplayTicker = candidate;
            }

            return (candidate, history);
        }

        throw new MarketSourceException(YahooProvider, "symbol-not-found");
    }

    /// <summary>The instrument's home market from the table (with <c>Market:HomeMarkets</c> on top), or null when it has none or the table does not know it.</summary>
    private HomeMarket? HomeMarketOf(MarketInstrument instrument) =>
        instrument.HomeMic is { } mic && options.Value.HomeMarketTable().TryGetValue(mic, out var market) ? market : null;

    private async Task QuoteAsync(Guid id)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var instrument = await db.MarketInstruments.FindAsync(id) ?? throw new MarketSourceException("market", "not-found");
        var symbol = await db.InstrumentSymbols.Where(s => s.InstrumentId == id && s.Provider == YahooProvider).Select(s => s.Symbol).FirstOrDefaultAsync();
        if (symbol is null || !AssetPageBlocks.HasPrice(instrument.AssetClass))
        {
            return;
        }

        var now = clock.GetUtcNow();
        var stored = await db.MarketQuotes.FirstOrDefaultAsync(q => q.InstrumentId == id);
        var venue = instrument.Venue;
        var known = venue is not null && calendar.Venues.Contains(venue);
        var open = known && calendar.IsOpen(venue!, now);
        // Open market: the stored quote must be younger than the TTL. Closed market: the end-of-day quote stands (fetched once if there is none). No calendar for the venue: at most a day old.
        var stale = open ? now - stored?.FetchedAt > options.Value.IntradayTtl : !known && now - stored?.FetchedAt > UnknownVenueQuoteMaxAge;
        if (stored is not null && !stale)
        {
            return;
        }

        var quotes = await provider.GetQuotesAsync([symbol], CancellationToken.None);
        if (quotes.FirstOrDefault(q => string.Equals(q.Symbol, symbol, StringComparison.OrdinalIgnoreCase)) is { } quote)
        {
            await MarketStore.UpsertQuotesAsync(db, new Dictionary<Guid, QuoteSnapshot> { [id] = quote }, now, CancellationToken.None);
            await db.SaveChangesAsync();
        }
    }

    private async Task<IntradayData?> IntradayAsync(Guid id)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var instrument = await db.MarketInstruments.FindAsync(id);
        if (instrument?.Venue is not { } venue || !calendar.Venues.Contains(venue) || !AssetPageBlocks.HasPrice(instrument.AssetClass))
        {
            return null;
        }

        var now = clock.GetUtcNow();
        if (!calendar.IsOpen(venue, now))
        {
            // Closed: the last session's bars if we have them, and nothing is fetched.
            var latest = await db.MarketIntradayCache.Where(c => c.InstrumentId == id).OrderByDescending(c => c.SessionDate).FirstOrDefaultAsync();

            return latest is null ? null : FromCache(latest, fromCache: true);
        }

        var sessionDate = ZoneTime.LocalDate(calendar.Schedule(venue).Zone, now);
        var cached = await db.MarketIntradayCache.FirstOrDefaultAsync(c => c.InstrumentId == id && c.SessionDate == sessionDate);
        if (cached is not null && cached.ExpiresAt > now)
        {
            return FromCache(cached, fromCache: true);
        }

        var symbol = await db.InstrumentSymbols.Where(s => s.InstrumentId == id && s.Provider == YahooProvider).Select(s => s.Symbol).FirstOrDefaultAsync();
        if (symbol is null)
        {
            return cached is null ? null : FromCache(cached, fromCache: true);
        }

        try
        {
            var series = await provider.GetIntradayAsync(symbol, CancellationToken.None);
            var bars = JsonSerializer.Serialize(series.Bars.Select(b => new CachedBar(b.Time.ToUnixTimeSeconds(), b.Open, b.High, b.Low, b.Close, b.Volume)), Json);
            if (cached is null)
            {
                cached = new MarketIntradayCache { InstrumentId = id, SessionDate = sessionDate, Source = MarketStore.Yahoo, Bars = bars };
                db.MarketIntradayCache.Add(cached);
            }

            cached.Bars = bars;
            cached.FetchedAt = now;
            cached.ExpiresAt = now + options.Value.IntradayTtl;
            await db.SaveChangesAsync();
            MarketMetrics.Loaded("intraday", null);

            return new IntradayData(series.Bars, sessionDate, now, false, series.Currency);
        }
        catch (MarketSourceException ex)
        {
            // The source failed: the stored bars (even stale) are better than none, and the page says how old they are.
            MarketMetrics.Loaded("intraday", ex.Code);

            return cached is null ? null : FromCache(cached, fromCache: true);
        }
    }

    private static IntradayData FromCache(MarketIntradayCache cache, bool fromCache) =>
        new(
            [.. (JsonSerializer.Deserialize<List<CachedBar>>(cache.Bars, Json) ?? []).Select(b => new IntradayBar(DateTimeOffset.FromUnixTimeSeconds(b.T), b.O, b.H, b.L, b.C, b.V))],
            cache.SessionDate,
            cache.FetchedAt,
            fromCache,
            null);

    private async Task ProfileAsync(Guid id)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var instrument = await db.MarketInstruments.FindAsync(id);
        if (instrument is not { AssetClass: AssetClass.Stock, Isin: { } isin })
        {
            return;
        }

        var now = clock.GetUtcNow();
        var existing = await db.CompanyProfiles.Where(p => p.InstrumentId == id).ToListAsync();
        if (existing.Count > 0 && existing.Max(p => p.FetchedAt) > now - options.Value.ProfileMaxAge)
        {
            return;
        }

        var symbol = await db.InstrumentSymbols.Where(s => s.InstrumentId == id && s.Provider == YahooProvider).Select(s => s.Symbol).FirstOrDefaultAsync();
        string? lastError = null;
        foreach (var source in profileSources)
        {
            try
            {
                if (await source.GetProfileAsync(isin, symbol?.Split('.')[0], CancellationToken.None) is not { } profile)
                {
                    continue;
                }

                var row = existing.FirstOrDefault(p => p.Source == source.Source);
                if (row is null)
                {
                    row = new MarketCompanyProfile { InstrumentId = id, Source = source.Source };
                    db.CompanyProfiles.Add(row);
                }

                (row.Sector, row.Industry, row.Country, row.LogoUrl, row.Website, row.FetchedAt) = (profile.Sector, profile.Industry, profile.Country, profile.LogoUrl, profile.Website, now);
                if (instrument.LogoUrl is null && profile.LogoUrl is not null)
                {
                    instrument.LogoUrl = profile.LogoUrl;
                }

                await db.SaveChangesAsync();

                return;
            }
            catch (MarketSourceException ex)
            {
                lastError = ex.Code;
            }
        }

        if (lastError is not null && existing.Count == 0)
        {
            throw new MarketSourceException("profile", lastError);
        }
    }

    private async Task DescriptionAsync(Guid id)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var instrument = await db.MarketInstruments.FindAsync(id);
        if (instrument is null)
        {
            return;
        }

        var now = clock.GetUtcNow();
        var existing = await db.AssetDescriptions.Where(d => d.InstrumentId == id).ToListAsync();
        if (existing.Count > 0 && existing.Max(d => d.FetchedAt) > now - options.Value.ProfileMaxAge)
        {
            return;
        }

        var wikidataId = seed.Instruments.FirstOrDefault(i => i.Key == instrument.Key)?.WikidataId;
        if (await wikipedia.GetAsync(instrument.Isin, wikidataId, CancellationToken.None) is not { } description)
        {
            return;
        }

        var row = existing.FirstOrDefault(d => d.Language == description.Language);
        if (row is null)
        {
            row = new MarketAssetDescription { InstrumentId = id, Language = description.Language, Title = description.Title, Text = description.Text, SourceUrl = description.SourceUrl, Licence = "CC BY-SA 4.0" };
            db.AssetDescriptions.Add(row);
        }

        (row.Title, row.Text, row.SourceUrl, row.WikidataId, row.FetchedAt) = (description.Title, description.Text, description.SourceUrl, description.WikidataId, now);
        await db.SaveChangesAsync();
    }

    private async Task FundamentalsAsync(Guid id)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var instrument = await db.MarketInstruments.FindAsync(id);
        if (instrument is not { AssetClass: AssetClass.Stock })
        {
            return;
        }

        var symbol = await db.InstrumentSymbols.Where(s => s.InstrumentId == id && s.Provider == YahooProvider).Select(s => s.Symbol).FirstOrDefaultAsync();
        if (symbol is null)
        {
            return;
        }

        var f = options.Value.Fundamentals;
        var now = clock.GetUtcNow();
        var snapshot = await db.FundamentalSnapshots.AsNoTracking().FirstOrDefaultAsync(s => s.InstrumentId == id && s.Source == MarketSources.YahooFundamentals);
        if (snapshot?.FetchedAt is { } fetched && now - fetched < f.StaleAfter)
        {
            return;
        }

        // A symbol Yahoo does not know is not asked again at every visit: the page shows the code until the back-off ends.
        if (snapshot is { LastErrorCode: { } lastCode, LastAttemptAt: { } attempt } && lastCode != "symbol-not-found" && now - attempt < f.FailureBackoff)
        {
            throw new MarketSourceException(MarketSources.YahooFundamentals, lastCode);
        }

        FundamentalsData data;
        try
        {
            data = await fundamentals.GetAsync(symbol, CancellationToken.None);
        }
        catch (MarketSourceException ex) when (ex.Code is not ("rate-limited" or "personal-use-disabled" or "network" or "timeout"))
        {
            await FundamentalsStore.RecordFailureAsync(db, id, MarketSources.YahooFundamentals, ex.Code, now, CancellationToken.None);
            await SaveIgnoringDuplicateAsync(db);

            throw;
        }

        var rates = await LatestFxRates.LoadAsync(db, now, CancellationToken.None);
        await FundamentalsStore.ApplyYearsAsync(db, id, data, now, CancellationToken.None);
        await FundamentalsStore.ApplySnapshotAsync(db, id, data, MarketCaps.ToEur(data.Snapshot.MarketCap, data.Snapshot.MarketCapCurrency, rates), now, CancellationToken.None);
        await ClassificationStore.ApplyYahooAsync(db, id, data.Snapshot.Sector, data.Snapshot.Industry, now, CancellationToken.None);
        await SaveIgnoringDuplicateAsync(db);
    }

    /// <summary>The nightly run on another replica stored the same year first: what it stored stands, and this load counts as done.</summary>
    private static async Task SaveIgnoringDuplicateAsync(MottainaiDbContext db)
    {
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
        }
    }

    private async Task DividendStatsAsync(Guid id)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var instrument = await db.MarketInstruments.FindAsync(id);
        if (instrument is not { AssetClass: AssetClass.Stock or AssetClass.Etp })
        {
            return;
        }

        var now = clock.GetUtcNow();
        var stats = await db.MarketDividendStats.FirstOrDefaultAsync(s => s.InstrumentId == id);
        var symbol = await db.InstrumentSymbols.Where(s => s.InstrumentId == id && s.Provider == YahooProvider).Select(s => s.Symbol).FirstOrDefaultAsync();
        if (symbol is null || (stats is not null && now - stats.FetchedAt < DividendStatsMaxAge))
        {
            return;
        }

        var reported = await provider.GetDividendStatsAsync(symbol, CancellationToken.None);
        var distribution = reported?.AnnualRate is > 0
            ? DistributionKind.Distributing
            // An ETF with a long history and not one dividend event accumulates (reinvests) its income.
            : instrument.AssetClass == AssetClass.Etp && !await db.MarketDividends.AnyAsync(d => d.InstrumentId == id) && await db.MarketDailyBars.CountAsync(b => b.InstrumentId == id) > 500
                ? DistributionKind.Accumulating
                : DistributionKind.Unknown;

        if (stats is null)
        {
            stats = new MarketDividendStats { InstrumentId = id, Source = MarketStore.Yahoo };
            db.MarketDividendStats.Add(stats);
        }

        (stats.AnnualRate, stats.NextExDate, stats.PayoutRatio, stats.Distribution, stats.FetchedAt) = (reported?.AnnualRate, reported?.NextExDate, reported?.PayoutRatio, distribution, now);
        await db.SaveChangesAsync();
    }
}

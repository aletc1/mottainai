using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// The nightly company-accounts run (INV-4). Four phases inside <c>Market:Fundamentals:RunTimeBudget</c>: stocks are priced on their home line (<see cref="HomeSymbolPhase"/>), the market caps that
/// are old are read again from batched quotes (50 symbols a call) so the size threshold can be applied, the universe is ordered (results just published first, then never fetched, then the stalest),
/// and each stock's accounts, snapshot and classification are fetched and stored. What the budget does not reach is next in the order tomorrow. A source that refuses (rate limit, the personal-use
/// switch off, no network) ends the phase and the run reports what it did; nothing is thrown away. Counts and technical codes only in the logs.
/// </summary>
public sealed class FundamentalsJob(
    IServiceScopeFactory scopes,
    HomeSymbolPhase homeSymbols,
    IMarketDataProvider quotes,
    IFundamentalsSource source,
    IOptions<MarketOptions> options,
    TimeProvider clock,
    ILogger<FundamentalsJob> logger) : IMarketRefreshJob
{
    private const int MaxConsecutiveFailures = 15;
    private const int QuoteChunk = 50;

    public MarketRunKind Kind => MarketRunKind.Fundamentals;

    public async Task<JobResult> RunAsync(MarketRefreshRun run, CancellationToken cancellationToken)
    {
        var o = options.Value;
        if (!o.AllowPersonalUseSources)
        {
            // The switch governs fundamentals exactly like prices: nothing is asked of Yahoo.
            return new JobResult(0, 0, 0, 0);
        }

        var deadline = clock.GetUtcNow() + o.Fundamentals.RunTimeBudget;
        var phases = new List<(string Name, PhaseResult Result)>();
        var symbols = await homeSymbols.RunAsync(deadline, cancellationToken);
        phases.Add(("home-symbols", symbols));
        Report(run, "home-symbols", symbols);

        var caps = symbols.StoppedBy is "rate-limited" or "personal-use-disabled" or "network" ? PhaseResult.Empty : await MarketCapsAsync(deadline, cancellationToken);
        phases.Add(("market-caps", caps));
        Report(run, "market-caps", caps);

        var blocked = new[] { symbols.StoppedBy, caps.StoppedBy }.Any(c => c is "rate-limited" or "personal-use-disabled" or "network");
        var accounts = blocked ? PhaseResult.Empty : await AccountsAsync(deadline, cancellationToken);
        phases.Add(("accounts", accounts));
        Report(run, "accounts", accounts);

        // The accounts are what the run is for: its counts are the run's. A phase that stopped on a refusal is an error code only when nothing at all could be done.
        var stopped = phases.Select(p => p.Result.StoppedBy).FirstOrDefault(c => c is not null and not "time-budget");
        if (stopped is not null && phases.Sum(p => p.Result.Ok) == 0)
        {
            throw new MarketSourceException(MarketSources.YahooFundamentals, stopped);
        }

        return new JobResult(accounts.Total, accounts.Ok, accounts.Failed, accounts.Total - accounts.Ok - accounts.Failed);
    }

    private void Report(MarketRefreshRun run, string phase, PhaseResult result)
    {
        logger.FundamentalsPhase(run.Id, phase, result.Total, result.Ok, result.Failed);
        if (result.StoppedBy is { } code)
        {
            logger.FundamentalsStopped(run.Id, phase, code);
        }
    }

    /// <summary>Reads again the market cap of the stocks whose cap is missing or older than <c>MarketCapMaxAge</c>, and states it in euros with the latest ECB rate.</summary>
    private async Task<PhaseResult> MarketCapsAsync(DateTimeOffset deadline, CancellationToken cancellationToken)
    {
        var f = options.Value.Fundamentals;
        List<(Guid Id, string Symbol)> due;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            var since = clock.GetUtcNow() - f.MarketCapMaxAge;
            // A snapshot stored before INV-6 has a cap but no price: it is read again once (and then at the pace of FailureBackoff if the quote still has none).
            var priceSince = clock.GetUtcNow() - f.FailureBackoff;
            var query = db.MarketInstruments.Where(i => i.IsActive && i.AssetClass == AssetClass.Stock);
            if (f.Regions.Length > 0)
            {
                query = query.Where(i => i.Region != null && f.Regions.Contains(i.Region.Value));
            }

            var rows = await (from i in query
                              join y in db.InstrumentSymbols.Where(s => s.Provider == "yahoo") on i.Id equals y.InstrumentId
                              join s in db.FundamentalSnapshots.Where(s => s.Source == MarketSources.YahooFundamentals) on i.Id equals s.InstrumentId into snapshots
                              from s in snapshots.DefaultIfEmpty()
                              where s == null || s.MarketCapTriedAt == null || s.MarketCapTriedAt < since || (s.Price == null && s.MarketCapTriedAt < priceSince)
                              orderby s == null || s.MarketCapTriedAt == null ? 0 : 1, s.MarketCapTriedAt
                              select new { i.Id, y.Symbol }).Take(f.MarketCapsPerRun).ToListAsync(cancellationToken);
            due = [.. rows.Select(r => (r.Id, r.Symbol))];
        }

        var (ok, failed) = (0, 0);
        foreach (var chunk in due.Chunk(QuoteChunk))
        {
            if (clock.GetUtcNow() >= deadline)
            {
                return new PhaseResult(due.Count, ok, failed, "time-budget");
            }

            IReadOnlyList<QuoteSnapshot> answered;
            try
            {
                answered = await quotes.GetQuotesAsync([.. chunk.Select(c => c.Symbol)], cancellationToken);
            }
            catch (MarketSourceException ex) when (ex.Code is "rate-limited" or "personal-use-disabled" or "network")
            {
                return new PhaseResult(due.Count, ok, failed, ex.Code);
            }
            catch (MarketSourceException)
            {
                failed += chunk.Length;
                continue;
            }

            var bySymbol = answered.ToDictionary(q => q.Symbol, StringComparer.OrdinalIgnoreCase);
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            var now = clock.GetUtcNow();
            var rates = await LatestFxRates.LoadAsync(db, now, cancellationToken);
            var batchOk = 0;
            foreach (var (id, symbol) in chunk)
            {
                if (bySymbol.TryGetValue(symbol, out var quote) && quote is { MarketCap: { } cap, Currency: { } currency })
                {
                    batchOk++;
                    await FundamentalsStore.ApplyMarketCapAsync(db, id, MarketSources.YahooFundamentals, cap, currency, MarketCaps.ToEur(cap, currency, rates), now, cancellationToken, quote.Price);
                    ok++;
                }
                else
                {
                    // No cap in the answer (an ETF-like line, a delisted symbol): the attempt is remembered so it is not asked again before the back-off, and the accounts of a stock that has them are not held back.
                    await FundamentalsStore.RecordCapMissAsync(db, id, MarketSources.YahooFundamentals, now, cancellationToken);
                    failed++;
                }
            }

            try
            {
                await SaveAsync(db, cancellationToken);
            }
            catch (DbUpdateException)
            {
                // A value the database refuses must not end the night: this batch is counted as failed and the next one goes on.
                (ok, failed) = (ok - batchOk, failed + batchOk);
            }
        }

        return new PhaseResult(due.Count, ok, failed);
    }

    private async Task<PhaseResult> AccountsAsync(DateTimeOffset deadline, CancellationToken cancellationToken)
    {
        var f = options.Value.Fundamentals;
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        IReadOnlyList<(FundamentalsCandidate Candidate, string Symbol)> order;
        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            var rows = await (from i in db.MarketInstruments.Where(i => i.IsActive && i.AssetClass == AssetClass.Stock)
                              join y in db.InstrumentSymbols.Where(s => s.Provider == "yahoo") on i.Id equals y.InstrumentId
                              join s in db.FundamentalSnapshots.Where(s => s.Source == MarketSources.YahooFundamentals && s.MarketCapEur != null) on i.Id equals s.InstrumentId
                              select new { i.Id, i.AssetClass, i.IsActive, i.Region, i.SecurityType, y.Symbol, s.MarketCapEur, s.FetchedAt, s.LastAttemptAt, s.LastErrorCode, s.NextEarningsDate, s.SourceIndustry, HasOfficial = i.OfficialCompanyId != null && db.FundamentalYears.Any(o => o.CompanyId == i.OfficialCompanyId && o.SupersededAt == null) })
                .ToListAsync(cancellationToken);
            var candidates = rows.Select(r => (new FundamentalsCandidate(r.Id, r.Symbol, r.IsActive, r.AssetClass, r.Region, r.SecurityType, r.MarketCapEur, r.FetchedAt, r.LastAttemptAt, r.LastErrorCode, r.NextEarningsDate, r.SourceIndustry, r.HasOfficial), r.Symbol))
                .Where(c => FundamentalsUniverse.Includes(c.Item1, f.MinMarketCapEur, f.Regions)).ToList();
            var ordered = StalenessOrder.Order(candidates.Select(c => c.Item1), now, today, f.StaleAfter, f.EarningsPriorityWindow, f.FailureBackoff);
            order = [.. ordered.Select(c => (c, c.Symbol))];
        }

        if (f.MaxFetchesPerRun > 0 && order.Count > f.MaxFetchesPerRun)
        {
            order = [.. order.Take(f.MaxFetchesPerRun)];
        }

        var (ok, failed, consecutive, done) = (0, 0, 0, 0);
        foreach (var (candidate, symbol) in order)
        {
            if (clock.GetUtcNow() >= deadline)
            {
                return new PhaseResult(order.Count, ok, failed, "time-budget");
            }

            done++;
            var code = await FetchOneAsync(candidate.Id, symbol, cancellationToken);
            if (code is "rate-limited" or "personal-use-disabled" or "network")
            {
                return new PhaseResult(order.Count, ok, failed, code);
            }

            if (code is null)
            {
                (ok, consecutive) = (ok + 1, 0);
            }
            else if (++consecutive >= MaxConsecutiveFailures)
            {
                // Fifteen in a row is the source being down, not fifteen odd companies.
                failed++;

                return new PhaseResult(order.Count, ok, failed, code);
            }
            else
            {
                failed++;
            }
        }

        return new PhaseResult(order.Count, ok, failed);
    }

    /// <summary>Fetches and stores one stock's accounts, snapshot and classification. Returns null on success, or the technical code of the failure (recorded on the snapshot).</summary>
    private async Task<string?> FetchOneAsync(Guid id, string symbol, CancellationToken cancellationToken)
    {
        FundamentalsData data;
        try
        {
            data = await source.GetAsync(symbol, cancellationToken);
        }
        catch (MarketSourceException ex)
        {
            if (ex.Code is not ("rate-limited" or "personal-use-disabled" or "network"))
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
                await FundamentalsStore.RecordFailureAsync(db, id, MarketSources.YahooFundamentals, ex.Code, clock.GetUtcNow(), cancellationToken);
                await SaveAsync(db, cancellationToken);
            }

            return ex.Code;
        }

        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
            var now = clock.GetUtcNow();
            var rates = await LatestFxRates.LoadAsync(db, now, cancellationToken);
            await FundamentalsStore.ApplyYearsAsync(db, id, data, now, cancellationToken);
            await FundamentalsStore.ApplySnapshotAsync(db, id, data, MarketCaps.ToEur(data.Snapshot.MarketCap, data.Snapshot.MarketCapCurrency, rates), now, cancellationToken);
            await ClassificationStore.ApplyYahooAsync(db, id, data.Snapshot.Sector, data.Snapshot.Industry, now, cancellationToken);
            try
            {
                // False: another replica or the on-demand load stored the same year first, and what it stored stands.
                _ = await SaveAsync(db, cancellationToken);
            }
            catch (DbUpdateException)
            {
                // The database refused a value (a figure beyond its columns): the failure is recorded so this stock does not sit first in the order every night.
                await using var failedScope = scopes.CreateAsyncScope();
                var failedDb = failedScope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
                await FundamentalsStore.RecordFailureAsync(failedDb, id, MarketSources.YahooFundamentals, "store-failed", clock.GetUtcNow(), cancellationToken);
                await SaveAsync(failedDb, cancellationToken);

                return "store-failed";
            }
        }

        return null;
    }

    private static async Task<bool> SaveAsync(MottainaiDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);

            return true;
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return false;
        }
    }
}

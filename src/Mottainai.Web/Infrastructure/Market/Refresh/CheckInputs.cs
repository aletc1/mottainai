using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Reads what the checks need from the stored tables and nothing from any source: the stocks of the universe, their accounts (the same rows and the same preference as the funnel), their newest price, the latest weekly run's evaluation of each, their stored
/// risk figures and two closes a year apart. History is loaded on demand elsewhere, so many stocks have none and their price-based lines say so.
/// </summary>
public static class CheckInputs
{
    private const int Chunk = 2000;
    private const int BarsChunk = 25;
    private const int BaseCloseSlackDays = 7;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly HashSet<string> NoteFigures = new(StringComparer.Ordinal) { "ebitda", "freeCashFlow", "netDebt", "dividendsPaid", "operatingIncome", "revenue", "epsDiluted", "dilutedShares" };

    public static async Task<CheckContext> LoadContextAsync(MottainaiDbContext db, DateTimeOffset asOf, CancellationToken cancellationToken)
    {
        var run = await db.FunnelRuns.AsNoTracking().OrderByDescending(r => r.AsOf).ThenByDescending(r => r.Id).FirstOrDefaultAsync(cancellationToken);
        var parameters = run is null ? new FunnelParameters() : FunnelJson.Read<FunnelParameters>(run.Params) ?? new FunnelParameters();
        var fx = await FunnelInputs.LoadFxAsync(db, asOf, cancellationToken);
        var reference = await db.CheckReferenceRates.AsNoTracking().OrderByDescending(r => r.SetAt).ThenByDescending(r => r.Id).FirstOrDefaultAsync(cancellationToken);

        var volatilities = await (from m in db.InstrumentRiskMetrics.AsNoTracking()
                                  join i in db.MarketInstruments.AsNoTracking() on m.InstrumentId equals i.Id
                                  where m.Basis == ReturnBasis.TotalReturn && m.Volatility != null && m.Volatility > 0 && i.AssetClass == AssetClass.Stock && i.IsActive && i.Region != null
                                  select new { Region = i.Region!.Value, Volatility = m.Volatility!.Value }).ToListAsync(cancellationToken);
        var medians = volatilities.GroupBy(v => v.Region).ToDictionary(
            g => g.Key,
            g =>
            {
                var sorted = g.Select(v => v.Volatility).Order().ToList();

                return new RegionVolatility(DecimalMath.Quantile(sorted, 0.5m), sorted.Count);
            });

        return new CheckContext(run, parameters, fx, reference is null ? null : new CheckReference(reference.Id, reference.Rate, reference.Label, reference.AsOf), medians);
    }

    /// <summary>The stocks the nightly run covers: active ordinary stocks (not receipts, funds, preference lines or shells) with a market cap at or above the funnel's universe threshold, in every region.</summary>
    public static async Task<List<Guid>> LoadUniverseAsync(MottainaiDbContext db, decimal minMarketCapEur, CancellationToken cancellationToken)
    {
        var rows = await (from i in db.MarketInstruments.AsNoTracking()
                          join s in db.FundamentalSnapshots.AsNoTracking() on i.Id equals s.InstrumentId
                          where i.AssetClass == AssetClass.Stock && i.IsActive && s.Source == MarketSources.YahooFundamentals && s.MarketCapEur >= minMarketCapEur
                          select new { i.Id, i.SecurityType, s.SourceIndustry }).ToListAsync(cancellationToken);

        return [.. rows.Where(r => SecurityKinds.IsOrdinaryShare(r.SecurityType) && !string.Equals(r.SourceIndustry, FundamentalsUniverse.ShellIndustry, StringComparison.OrdinalIgnoreCase)).Select(r => r.Id).Order()];
    }

    public static async Task<List<CheckInput>> LoadInputsAsync(MottainaiDbContext db, IReadOnlyCollection<Guid> ids, CheckContext context, CancellationToken cancellationToken)
    {
        var idList = ids.ToList();
        var instruments = await db.MarketInstruments.AsNoTracking().Where(i => idList.Contains(i.Id)).Select(i => new { i.Id, i.Key, i.Region, i.OfficialCompanyId, i.Currency }).ToListAsync(cancellationToken);
        var classifications = (await db.InstrumentClassifications.AsNoTracking().Where(c => idList.Contains(c.InstrumentId)).ToListAsync(cancellationToken)).ToDictionary(c => c.InstrumentId);
        var snapshots = (await db.FundamentalSnapshots.AsNoTracking().Where(s => s.Source == MarketSources.YahooFundamentals && idList.Contains(s.InstrumentId))
            .Select(s => new { s.InstrumentId, s.Price, s.PriceAt, s.MarketCapCurrency, s.MarketCap }).ToListAsync(cancellationToken)).ToDictionary(s => s.InstrumentId);
        var quotes = (await db.MarketQuotes.AsNoTracking().Where(q => idList.Contains(q.InstrumentId)).Select(q => new { q.InstrumentId, q.Price, q.Currency, q.MarketTime, q.FetchedAt }).ToListAsync(cancellationToken)).ToDictionary(q => q.InstrumentId);
        var risks = (await db.InstrumentRiskMetrics.AsNoTracking().Where(r => r.Basis == ReturnBasis.TotalReturn && idList.Contains(r.InstrumentId)).ToListAsync(cancellationToken)).ToDictionary(r => r.InstrumentId);

        var evaluations = new Dictionary<Guid, CheckFunnel>();
        if (context.FunnelRun is { } run)
        {
            var rows = await db.FunnelEvaluations.AsNoTracking().Where(e => e.RunId == run.Id && idList.Contains(e.InstrumentId))
                .Select(e => new { e.InstrumentId, e.Stage, e.FailedRule, e.QualityPct, e.PeerLevel, e.Valuation }).ToListAsync(cancellationToken);
            foreach (var e in rows)
            {
                evaluations[e.InstrumentId] = new CheckFunnel(run.Id, run.AsOf, e.Stage, e.FailedRule, e.QualityPct, e.PeerLevel, FunnelJson.Read<ValuationRange>(e.Valuation), context.FunnelParameters.ValuationYears);
            }
        }

        var years = await LoadYearsAsync(db, instruments.Select(i => (i.Id, i.OfficialCompanyId)).ToList(), cancellationToken);
        var flags = await LoadFlagsAsync(db, years, cancellationToken);
        var bars = await LoadBarsAsync(db, idList, years, instruments.ToDictionary(i => i.Id, i => i.Currency), cancellationToken);

        return [.. instruments.OrderBy(i => i.Key, StringComparer.Ordinal).Select(i =>
        {
            snapshots.TryGetValue(i.Id, out var snapshot);
            quotes.TryGetValue(i.Id, out var quote);
            classifications.TryGetValue(i.Id, out var classification);
            var (price, currency, at) = NewestPrice(snapshot?.Price, snapshot?.MarketCapCurrency, snapshot?.PriceAt, quote?.Price, quote?.Currency, quote?.MarketTime ?? quote?.FetchedAt);
            var region = i.Region;
            var ranked = region is { } r && context.FunnelParameters.RankedRegions.Contains(r);
            var volatility = region is { } home && context.Volatility.TryGetValue(home, out var v) ? v : null;
            risks.TryGetValue(i.Id, out var risk);

            return new CheckInput(
                i.Id,
                i.Key,
                region,
                ranked,
                classification?.SectorKey,
                classification?.IndustryKey,
                classification?.Origin,
                years.GetValueOrDefault(i.Id) ?? [],
                price,
                currency,
                at,
                evaluations.GetValueOrDefault(i.Id),
                bars.Closes.GetValueOrDefault(i.Id) ?? [],
                risk is null ? null : new CheckRisk(risk.AsOfDate, risk.YearsOfHistory, risk.Volatility, risk.MaxDrawdown),
                bars.Moves.GetValueOrDefault(i.Id),
                volatility,
                context.Reference,
                flags.GetValueOrDefault(i.Id) ?? new Dictionary<string, IReadOnlyList<string>>(),
                snapshot?.MarketCap,
                snapshot?.MarketCapCurrency);
        })];
    }

    /// <summary>The newer of the snapshot's price and the stored quote: the end-of-day job refreshes the quote of a stock with a calendar every evening, the nightly fundamentals job the snapshot of the others.</summary>
    private static (decimal? Price, string? Currency, DateTimeOffset? At) NewestPrice(decimal? snapshotPrice, string? snapshotCurrency, DateTimeOffset? snapshotAt, decimal? quotePrice, string? quoteCurrency, DateTimeOffset? quoteAt)
    {
        var snapshotUsable = snapshotPrice is > 0 && snapshotAt is not null && snapshotCurrency is not null;
        var quoteUsable = quotePrice is > 0 && quoteAt is not null && quoteCurrency is not null;
        if (quoteUsable && (!snapshotUsable || quoteAt > snapshotAt))
        {
            return (quotePrice, quoteCurrency, quoteAt);
        }

        return snapshotUsable ? (snapshotPrice, snapshotCurrency, snapshotAt) : (null, null, null);
    }

    /// <summary>An instrument's accounts are its own rows (Yahoo) plus those of the official company it is linked to; the official one wins per fiscal year: the call the funnel makes.</summary>
    private static async Task<Dictionary<Guid, List<MarketFundamentalYear>>> LoadYearsAsync(MottainaiDbContext db, List<(Guid Id, Guid? CompanyId)> instruments, CancellationToken cancellationToken)
    {
        var byInstrument = new Dictionary<Guid, List<MarketFundamentalYear>>();
        foreach (var chunk in instruments.Select(i => (Guid?)i.Id).Chunk(Chunk))
        {
            var ids = chunk.ToList();
            var rows = await db.FundamentalYears.AsNoTracking().Where(y => y.SupersededAt == null && ids.Contains(y.InstrumentId)).WithoutNotes().ToListAsync(cancellationToken);
            foreach (var group in rows.GroupBy(y => y.InstrumentId!.Value))
            {
                byInstrument[group.Key] = [.. group];
            }
        }

        var byCompany = new Dictionary<Guid, List<MarketFundamentalYear>>();
        foreach (var chunk in instruments.Where(i => i.CompanyId is not null).Select(i => i.CompanyId).Distinct().Chunk(Chunk))
        {
            var ids = chunk.ToList();
            var rows = await db.FundamentalYears.AsNoTracking().Where(y => y.SupersededAt == null && ids.Contains(y.CompanyId)).WithoutNotes().ToListAsync(cancellationToken);
            foreach (var group in rows.GroupBy(y => y.CompanyId!.Value))
            {
                byCompany[group.Key] = [.. group];
            }
        }

        var result = new Dictionary<Guid, List<MarketFundamentalYear>>();
        foreach (var (id, companyId) in instruments)
        {
            var own = byInstrument.GetValueOrDefault(id) ?? [];
            var official = companyId is { } company ? byCompany.GetValueOrDefault(company) ?? [] : [];
            if (own.Count + official.Count > 0)
            {
                result[id] = AnnualAccountsView.PreferredPerYear(own.Concat(official));
            }
        }

        return result;
    }

    /// <summary>The flags (<c>derived</c>, <c>inferred</c>…) of the figures of the latest year's official row, by figure name. Yahoo rows have no notes.</summary>
    private static async Task<Dictionary<Guid, IReadOnlyDictionary<string, IReadOnlyList<string>>>> LoadFlagsAsync(MottainaiDbContext db, Dictionary<Guid, List<MarketFundamentalYear>> years, CancellationToken cancellationToken)
    {
        // An official row belongs to a company, so two share classes of one company read the same row: it maps to every instrument that reads it.
        var latest = years.Select(y => (InstrumentId: y.Key, Row: FunnelAccounts.Normalise(y.Value).LastOrDefault())).Where(x => x.Row is not null && AccountSources.IsOfficial(x.Row.Source)).GroupBy(x => x.Row!.Id).ToDictionary(g => g.Key, g => g.Select(x => x.InstrumentId).ToList());
        var result = new Dictionary<Guid, IReadOnlyDictionary<string, IReadOnlyList<string>>>();
        foreach (var chunk in latest.Keys.Chunk(Chunk))
        {
            var rowIds = chunk.ToList();
            var rows = await db.FundamentalYears.AsNoTracking().Where(y => rowIds.Contains(y.Id)).Select(y => new { y.Id, y.FigureNotes }).ToListAsync(cancellationToken);
            foreach (var row in rows)
            {
                if (row.FigureNotes is not { Length: > 0 } json)
                {
                    continue;
                }

                var notes = JsonSerializer.Deserialize<Dictionary<string, FigureNote>>(json, Json) ?? [];
                var flags = notes.Where(n => NoteFigures.Contains(n.Key) && n.Value.Flags.Count > 0).OrderBy(n => n.Key, StringComparer.Ordinal).ToDictionary(n => n.Key, n => n.Value.Flags);
                foreach (var instrumentId in latest[row.Id])
                {
                    result[instrumentId] = flags;
                }
            }
        }

        return result;
    }

    private sealed record BarFacts(Dictionary<Guid, IReadOnlyList<FunnelYearEndClose>> Closes, Dictionary<Guid, CheckMoves> Moves);

    /// <summary>The closes at the ends of the fiscal years (the funnel's) and the last close with the one a year before, for the stocks that have stored history. Twenty-five stocks at a time, reduced at once to a few closes each.</summary>
    private static async Task<BarFacts> LoadBarsAsync(MottainaiDbContext db, List<Guid> ids, Dictionary<Guid, List<MarketFundamentalYear>> years, Dictionary<Guid, string?> instrumentCurrencies, CancellationToken cancellationToken)
    {
        var closes = new Dictionary<Guid, IReadOnlyList<FunnelYearEndClose>>();
        var moves = new Dictionary<Guid, CheckMoves>();
        var withBars = new List<Guid>();
        foreach (var chunk in ids.Chunk(Chunk))
        {
            var part = chunk.ToList();
            withBars.AddRange(await db.MarketDailyBars.AsNoTracking().Where(b => part.Contains(b.InstrumentId)).Select(b => b.InstrumentId).Distinct().ToListAsync(cancellationToken));
        }

        foreach (var chunk in withBars.Order().Chunk(BarsChunk))
        {
            var part = chunk.ToList();
            var yearEnds = part.ToDictionary(id => id, id => (IReadOnlyList<YearEnd>)[.. FunnelAccounts.Normalise(years.GetValueOrDefault(id) ?? []).Select(y => new YearEnd(y.FiscalYear, y.PeriodEnd))]);
            var lastDates = await db.MarketDailyBars.AsNoTracking().Where(b => part.Contains(b.InstrumentId)).GroupBy(b => b.InstrumentId).Select(g => new { Id = g.Key, Last = g.Max(b => b.BarDate) }).ToDictionaryAsync(g => g.Id, g => g.Last, cancellationToken);
            var oldest = lastDates.Values.Min().AddYears(-1).AddDays(-BaseCloseSlackDays);
            foreach (var ends in yearEnds.Values.Where(e => e.Count > 0))
            {
                var first = ends.Min(y => y.PeriodEnd).AddDays(-YearEndCloses.MaxDaysBefore);
                oldest = first < oldest ? first : oldest;
            }

            var bars = await db.MarketDailyBars.AsNoTracking()
                .Where(b => part.Contains(b.InstrumentId) && b.BarDate >= oldest)
                .OrderBy(b => b.InstrumentId).ThenBy(b => b.BarDate)
                .Select(b => new { b.InstrumentId, b.BarDate, b.Close, b.Currency })
                .ToListAsync(cancellationToken);
            foreach (var group in bars.GroupBy(b => b.InstrumentId))
            {
                var series = group.ToList();
                if (yearEnds[group.Key].Count > 0)
                {
                    var picked = YearEndCloses.Pick(yearEnds[group.Key], [.. series.Select(b => (b.BarDate, b.Close, b.Currency ?? instrumentCurrencies.GetValueOrDefault(group.Key) ?? string.Empty))]);
                    if (picked.Count > 0)
                    {
                        closes[group.Key] = picked;
                    }
                }

                if (Move(series.Select(b => (b.BarDate, b.Close)).ToList()) is { } move)
                {
                    moves[group.Key] = move;
                }
            }
        }

        return new BarFacts(closes, moves);
    }

    /// <summary>The last close and the last one on or before the same day a year earlier, no more than a week before it; null when the history does not reach back that far.</summary>
    public static CheckMoves? Move(IReadOnlyList<(DateOnly Date, decimal Close)> series)
    {
        if (series.Count == 0 || series[^1].Close <= 0)
        {
            return null;
        }

        var last = series[^1];
        var target = last.Date.AddYears(-1);
        var baseBar = series.Where(b => b.Date <= target && b.Close > 0).Cast<(DateOnly Date, decimal Close)?>().LastOrDefault();

        return baseBar is { } found && target.DayNumber - found.Date.DayNumber <= BaseCloseSlackDays ? new CheckMoves(last.Date, last.Close, found.Date, found.Close) : null;
    }
}

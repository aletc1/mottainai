using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// The end-of-day refresh of one venue (<c>EndOfDay</c>) or of the crypto market (<c>Crypto</c>): batched quotes for every active instrument priced on that venue, then today's bar appended only for
/// the instruments that already have a history (the rest get theirs, whole, the first time somebody looks), and their risk figures recomputed. A day with no new bar is a no-op. If the bars
/// of two consecutive sessions disagree about yesterday's close, the stored history is out of date (a split or a restatement): it is dropped, and the next view fetches it whole again.
/// </summary>
public sealed class EndOfDayJob(IServiceScopeFactory scopes, IMarketDataProvider provider, ExchangeCalendar calendar, TimeProvider clock, MarketRunKind kind) : IMarketRefreshJob
{
    private const string YahooProvider = "yahoo";
    private const decimal CloseTolerance = 0.005m;

    public MarketRunKind Kind => kind;

    public async Task<JobResult> RunAsync(MarketRefreshRun run, CancellationToken cancellationToken)
    {
        var venue = run.Scope;
        var now = clock.GetUtcNow();
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();

        var rows = await db.MarketInstruments.Where(i => i.IsActive && i.Venue == venue)
            .Join(db.InstrumentSymbols.Where(s => s.Provider == YahooProvider), i => i.Id, s => s.InstrumentId, (i, s) => new { i.Id, s.Symbol })
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return new JobResult(0, 0, 0, 0);
        }

        var received = (await provider.GetQuotesAsync([.. rows.Select(r => r.Symbol).Distinct(StringComparer.OrdinalIgnoreCase)], cancellationToken))
            .ToDictionary(q => q.Symbol, StringComparer.OrdinalIgnoreCase);
        var quotes = rows.Where(r => received.ContainsKey(r.Symbol)).ToDictionary(r => r.Id, r => received[r.Symbol]);
        await MarketStore.UpsertQuotesAsync(db, quotes, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        var zone = calendar.Schedule(venue).Zone;
        var appended = 0;
        var skipped = 0;
        foreach (var (id, quote) in quotes)
        {
            var last = await db.MarketDailyBars.Where(b => b.InstrumentId == id).OrderByDescending(b => b.BarDate).FirstOrDefaultAsync(cancellationToken);
            if (last is null)
            {
                continue; // no history yet: it is fetched whole on first view
            }

            // The crypto window opens just after midnight UTC: the quote is the close of the day that just ended, not a bar of the day that has barely begun.
            var date = venue != "CRYPTO" && quote.MarketTime is { } time ? ZoneTime.LocalDate(zone, time) : calendar.LastCompletedSessionDate(venue, now);
            if (date <= last.BarDate)
            {
                skipped++;

                continue;
            }

            if (IsStale(last, quote, date))
            {
                db.MarketDailyBars.RemoveRange(await db.MarketDailyBars.Where(b => b.InstrumentId == id).ToListAsync(cancellationToken));
                await db.SaveChangesAsync(cancellationToken);
                skipped++;

                continue;
            }

            if (date.DayNumber - last.BarDate.DayNumber > 5)
            {
                skipped++; // a gap: the next view back-fills it with a whole history

                continue;
            }

            db.MarketDailyBars.Add(new MarketDailyBar
            {
                InstrumentId = id,
                BarDate = date,
                High = quote.DayHigh,
                Low = quote.DayLow,
                Close = quote.Price,
                // No dividend today: the adjustment of the last bar carries over.
                AdjClose = last.Close == 0 ? quote.Price : Math.Round(quote.Price * (last.AdjClose / last.Close), 8),
                Volume = quote.Volume,
                Currency = quote.Currency ?? last.Currency,
                Source = MarketStore.Yahoo,
                FetchedAt = now,
            });
            await db.SaveChangesAsync(cancellationToken);
            await MarketStore.RecomputeRiskAsync(db, id, await MarketStore.LoadBarsAsync(db, id, cancellationToken), quote.Currency ?? last.Currency, now, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            appended++;
        }

        return new JobResult(rows.Count, quotes.Count, rows.Count - quotes.Count, skipped);
    }

    /// <summary>
    /// Yesterday's close as the source states it must equal the close stored for the previous session (consecutive trading days only: after a missed day the two legitimately differ).
    /// A difference beyond rounding means the stored history was adjusted for something since.
    /// </summary>
    private static bool IsStale(MarketDailyBar last, QuoteSnapshot quote, DateOnly date)
    {
        var consecutive = date.DayNumber - last.BarDate.DayNumber == 1 || (date.DayOfWeek == DayOfWeek.Monday && date.DayNumber - last.BarDate.DayNumber == 3);

        return consecutive && quote.PreviousClose is { } previous && last.Close != 0 && Math.Abs(previous - last.Close) / last.Close > CloseTolerance;
    }
}

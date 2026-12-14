using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Writes fundamentals the way ADR 0017 says: <b>a past year is never overwritten</b>. Same values: the row is only confirmed. Other values: the old row is marked superseded and a new row is added,
/// so the table can say what was known when. A figure a later answer lacks is carried over from the stored row rather than dropped (an incomplete answer must not make the data worse). Nothing
/// is deleted. Tracked EF only; the caller saves, and treats a unique violation as the other replica having stored the same thing first.
/// </summary>
public static class FundamentalsStore
{
    public static async Task<FundamentalsStoreResult> ApplyYearsAsync(MottainaiDbContext db, Guid instrumentId, FundamentalsData data, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var current = await db.FundamentalYears.Where(y => y.InstrumentId == instrumentId && y.Source == data.Source && y.SupersededAt == null).ToListAsync(cancellationToken);
        var (added, superseded, confirmed) = (0, 0, 0);
        foreach (var year in data.Years.OrderBy(y => y.PeriodEnd))
        {
            var fiscalYear = FiscalYears.Of(year.PeriodEnd);
            var stored = current.FirstOrDefault(y => y.FiscalYear == fiscalYear);
            var next = new MarketFundamentalYear
            {
                InstrumentId = instrumentId, FiscalYear = fiscalYear, PeriodEnd = year.PeriodEnd, Currency = year.Currency, DebtIncludesLeases = year.DebtIncludesLeases,
                Source = data.Source, FetchedAt = now, LastConfirmedAt = now,
            };
            foreach (var figure in FundamentalFigures.All)
            {
                next.SetFigure(figure, year.Figures.TryGetValue(figure, out var value) ? value : stored?.Figure(figure));
            }

            if (stored is null)
            {
                db.FundamentalYears.Add(next);
                added++;
            }
            else if (Same(stored, next))
            {
                stored.LastConfirmedAt = now;
                confirmed++;
            }
            else
            {
                stored.SupersededAt = now;
                db.FundamentalYears.Add(next);
                superseded++;
            }
        }

        return new FundamentalsStoreResult(added, superseded, confirmed);
    }

    public static async Task ApplySnapshotAsync(MottainaiDbContext db, Guid instrumentId, FundamentalsData data, decimal? marketCapEur, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var snapshot = await FindOrAddAsync(db, instrumentId, data.Source, cancellationToken);
        var incoming = data.Snapshot;
        // The previous scheduled results date is kept when a fetch finds a later one: a refresh runs first for the stocks whose date has just passed.
        if (snapshot.NextEarningsDate is { } previous && incoming.NextEarningsDate is { } latest && latest > previous)
        {
            snapshot.LastEarningsDate = previous;
        }

        // The cap of a batched quote travels with its price and date (the funnel pairs them): a full fetch only fills a cap that has no such pair, so the two never come from different days.
        if (Bounded(incoming.MarketCap) is { } cap && (snapshot.MarketCap is null || snapshot.Price is null))
        {
            (snapshot.MarketCap, snapshot.MarketCapCurrency, snapshot.MarketCapEur, snapshot.MarketCapAt) = (cap, incoming.MarketCapCurrency, Bounded(marketCapEur), now);
        }

        (snapshot.EnterpriseValue, snapshot.TrailingPe, snapshot.FinancialCurrency) = (Bounded(incoming.EnterpriseValue), BoundedRatio(incoming.TrailingPe), incoming.FinancialCurrency);
        (snapshot.LastFiscalYearEnd, snapshot.NextEarningsDate) = (incoming.LastFiscalYearEnd, incoming.NextEarningsDate ?? snapshot.NextEarningsDate);
        (snapshot.SourceSector, snapshot.SourceIndustry) = (incoming.Sector ?? snapshot.SourceSector, incoming.Industry ?? snapshot.SourceIndustry);
        (snapshot.FetchedAt, snapshot.LastAttemptAt, snapshot.LastErrorCode) = (now, now, null);
    }

    /// <summary>The market cap read from a batched quote: stored on the snapshot without counting as a fundamentals fetch.</summary>
    public static async Task ApplyMarketCapAsync(MottainaiDbContext db, Guid instrumentId, string source, decimal cap, string currency, decimal? capEur, DateTimeOffset now, CancellationToken cancellationToken, decimal? price = null)
    {
        var snapshot = await FindOrAddAsync(db, instrumentId, source, cancellationToken);
        if (price is > 0)
        {
            (snapshot.Price, snapshot.PriceAt) = (price, now);
        }

        (snapshot.MarketCap, snapshot.MarketCapCurrency, snapshot.MarketCapEur, snapshot.MarketCapAt, snapshot.MarketCapTriedAt) = (Bounded(cap), currency, Bounded(capEur), now, now);
        // A symbol that was missing when an earlier night looked is no longer the reason: it must not hold back the first fetch of the accounts.
        if (snapshot.LastErrorCode is "symbol-not-found")
        {
            (snapshot.LastErrorCode, snapshot.LastAttemptAt) = (null, null);
        }
    }

    /// <summary>The quote of a stock came back without a market cap: remembered, so the next night does not ask for it again before <c>FailureBackoff</c>. Nothing else on the snapshot moves.</summary>
    public static async Task RecordCapMissAsync(MottainaiDbContext db, Guid instrumentId, string source, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var snapshot = await FindOrAddAsync(db, instrumentId, source, cancellationToken);
        snapshot.MarketCapTriedAt = now;
    }

    /// <summary>A value that <c>numeric(18,2)</c> cannot hold is a source's unit error, not a company: it is stored as missing, like the figures of a year.</summary>
    private static decimal? Bounded(decimal? value) => value is { } v && Math.Abs(v) <= FundamentalFigures.MaxMagnitude ? v : null;

    private static decimal? BoundedRatio(decimal? value) => value is { } v && Math.Abs(v) < 100_000_000_000_000m ? v : null;

    /// <summary>A failed attempt is recorded on the snapshot (when and which technical code) without touching what is stored: the page keeps showing the last good data with its date.</summary>
    public static async Task RecordFailureAsync(MottainaiDbContext db, Guid instrumentId, string source, string code, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var snapshot = await FindOrAddAsync(db, instrumentId, source, cancellationToken);
        (snapshot.LastAttemptAt, snapshot.LastErrorCode) = (now, code.Length > 40 ? code[..40] : code);
    }

    private static async Task<MarketFundamentalSnapshot> FindOrAddAsync(MottainaiDbContext db, Guid instrumentId, string source, CancellationToken cancellationToken)
    {
        var snapshot = db.FundamentalSnapshots.Local.FirstOrDefault(s => s.InstrumentId == instrumentId && s.Source == source)
            ?? await db.FundamentalSnapshots.FirstOrDefaultAsync(s => s.InstrumentId == instrumentId && s.Source == source, cancellationToken);
        if (snapshot is null)
        {
            snapshot = new MarketFundamentalSnapshot { InstrumentId = instrumentId, Source = source };
            db.FundamentalSnapshots.Add(snapshot);
        }

        return snapshot;
    }

    private static bool Same(MarketFundamentalYear stored, MarketFundamentalYear next) =>
        stored.PeriodEnd == next.PeriodEnd && stored.Currency == next.Currency && stored.DebtIncludesLeases == next.DebtIncludesLeases
        && FundamentalFigures.All.All(f => stored.Figure(f) == next.Figure(f));
}

using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>What a store of one instrument's fundamentals did: years added, years replaced by a newer statement of the same year, years seen again unchanged.</summary>
public sealed record FundamentalsStoreResult(int Added, int Superseded, int Confirmed);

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

        if (incoming.MarketCap is not null)
        {
            (snapshot.MarketCap, snapshot.MarketCapCurrency, snapshot.MarketCapEur, snapshot.MarketCapAt) = (incoming.MarketCap, incoming.MarketCapCurrency, marketCapEur, now);
        }

        (snapshot.EnterpriseValue, snapshot.TrailingPe, snapshot.FinancialCurrency) = (incoming.EnterpriseValue, incoming.TrailingPe, incoming.FinancialCurrency);
        (snapshot.LastFiscalYearEnd, snapshot.NextEarningsDate) = (incoming.LastFiscalYearEnd, incoming.NextEarningsDate ?? snapshot.NextEarningsDate);
        (snapshot.SourceSector, snapshot.SourceIndustry) = (incoming.Sector ?? snapshot.SourceSector, incoming.Industry ?? snapshot.SourceIndustry);
        (snapshot.FetchedAt, snapshot.LastAttemptAt, snapshot.LastErrorCode) = (now, now, null);
    }

    /// <summary>The market cap read from a batched quote: stored on the snapshot without counting as a fundamentals fetch.</summary>
    public static async Task ApplyMarketCapAsync(MottainaiDbContext db, Guid instrumentId, string source, decimal cap, string currency, decimal? capEur, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var snapshot = await FindOrAddAsync(db, instrumentId, source, cancellationToken);
        (snapshot.MarketCap, snapshot.MarketCapCurrency, snapshot.MarketCapEur, snapshot.MarketCapAt) = (cap, currency, capEur, now);
    }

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

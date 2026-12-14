using System.Data;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// Reads what the weekly screen needs from the stored tables, nothing from any source: the stocks of the ranked regions (and the ones the previous run evaluated, so an exit always has a reason), their
/// market cap and price (the last batched quote), their sector, their accounts, the ECB rates, and the closes at the ends of their fiscal years. Reads run in one repeatable-read transaction, so the
/// run sees one consistent state however long the nightly jobs take around it.
/// </summary>
public static class FunnelInputs
{
    private const int YearsChunk = 2000;
    private const int BarsChunk = 25;

    public static async Task<IReadOnlyList<FunnelCompany>> LoadCompaniesAsync(MottainaiDbContext db, FunnelParameters p, IReadOnlySet<Guid> previouslyEvaluated, CancellationToken cancellationToken)
    {
        var regions = p.RankedRegions.ToList();
        var instruments = await db.MarketInstruments.AsNoTracking()
            .Where(i => i.AssetClass == AssetClass.Stock && ((i.IsActive && i.Region != null && regions.Contains(i.Region.Value)) || previouslyEvaluated.Contains(i.Id)))
            .Select(i => new { i.Id, i.Key, i.IsActive, i.SecurityType, i.Region, i.Country, i.IssuerLei, i.OfficialCompanyId })
            .ToListAsync(cancellationToken);

        var withSymbol = (await db.InstrumentSymbols.AsNoTracking().Where(s => s.Provider == "yahoo").Select(s => s.InstrumentId).ToListAsync(cancellationToken)).ToHashSet();
        var snapshots = (await db.FundamentalSnapshots.AsNoTracking().Where(s => s.Source == MarketSources.YahooFundamentals)
            .Select(s => new { s.InstrumentId, s.MarketCapEur, s.MarketCap, s.MarketCapCurrency, s.MarketCapAt, s.Price, s.PriceAt, s.SourceIndustry })
            .ToListAsync(cancellationToken)).ToDictionary(s => s.InstrumentId);
        var classifications = (await db.InstrumentClassifications.AsNoTracking().ToListAsync(cancellationToken)).ToDictionary(c => c.InstrumentId);

        // An instrument's accounts are its own rows (Yahoo) plus those of the official company it is linked to (SEC, ESEF); the official one wins per fiscal year.
        var years = new Dictionary<Guid, List<MarketFundamentalYear>>();
        var byInstrument = new Dictionary<Guid, List<MarketFundamentalYear>>();
        foreach (var chunk in instruments.Select(i => i.Id).Chunk(YearsChunk))
        {
            var ids = chunk.Select(id => (Guid?)id).ToList();
            var rows = await db.FundamentalYears.AsNoTracking().Where(y => y.SupersededAt == null && ids.Contains(y.InstrumentId)).WithoutNotes().ToListAsync(cancellationToken);
            foreach (var group in rows.GroupBy(y => y.InstrumentId!.Value))
            {
                byInstrument[group.Key] = [.. group];
            }
        }

        var byCompany = new Dictionary<Guid, List<MarketFundamentalYear>>();
        foreach (var chunk in instruments.Where(i => i.OfficialCompanyId is not null).Select(i => i.OfficialCompanyId).Distinct().Chunk(YearsChunk))
        {
            var ids = chunk.ToList();
            var rows = await db.FundamentalYears.AsNoTracking().Where(y => y.SupersededAt == null && ids.Contains(y.CompanyId)).WithoutNotes().ToListAsync(cancellationToken);
            foreach (var group in rows.GroupBy(y => y.CompanyId!.Value))
            {
                byCompany[group.Key] = [.. group];
            }
        }

        foreach (var i in instruments)
        {
            var own = byInstrument.GetValueOrDefault(i.Id) ?? [];
            var official = i.OfficialCompanyId is { } company ? byCompany.GetValueOrDefault(company) ?? [] : [];
            if (own.Count + official.Count > 0)
            {
                years[i.Id] = AnnualAccountsView.PreferredPerYear(own.Concat(official));
            }
        }

        return [.. instruments.Select(i =>
        {
            snapshots.TryGetValue(i.Id, out var s);
            classifications.TryGetValue(i.Id, out var c);

            return new FunnelCompany(
                i.Id, i.Key, i.IsActive, i.SecurityType, withSymbol.Contains(i.Id), s?.SourceIndustry, i.Region, i.Country, c?.SectorKey, c?.IndustryKey, c?.Origin, i.IssuerLei,
                s?.MarketCapEur, s?.MarketCap, s?.MarketCapCurrency, s?.MarketCapAt, s?.Price, s?.PriceAt, years.GetValueOrDefault(i.Id) ?? [], i.OfficialCompanyId);
        })];
    }

    /// <summary>The ECB rates the run converts with, back to eight years (the oldest fiscal year it reads) before the as-of.</summary>
    public static async Task<FxTable> LoadFxAsync(MottainaiDbContext db, DateTimeOffset asOf, CancellationToken cancellationToken)
    {
        var since = DateOnly.FromDateTime(asOf.UtcDateTime).AddYears(-8);

        return new FxTable(await db.FxRates.AsNoTracking().Where(r => r.RateDate >= since).ToListAsync(cancellationToken));
    }

    /// <summary>
    /// The closes at the ends of the fiscal years, for the stocks that have stored history (it is loaded on demand, so most stocks have none). Twenty-five stocks at a time, reduced at once to the few
    /// closes each needs, so the memory stays small however long the histories are.
    /// </summary>
    public static async Task<Dictionary<Guid, IReadOnlyList<FunnelYearEndClose>>> LoadClosesAsync(MottainaiDbContext db, FunnelScreen screen, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, IReadOnlyList<FunnelYearEndClose>>();
        var ids = new List<Guid>();
        foreach (var chunk in screen.ValuationInstrumentIds.Chunk(YearsChunk))
        {
            ids.AddRange(await db.MarketInstruments.AsNoTracking().Where(i => chunk.Contains(i.Id) && db.MarketDailyBars.Any(b => b.InstrumentId == i.Id)).Select(i => i.Id).ToListAsync(cancellationToken));
        }

        foreach (var chunk in ids.Order().Chunk(BarsChunk))
        {
            // A bar with no currency of its own is in the one the instrument trades in.
            var currencies = await db.MarketInstruments.AsNoTracking().Where(i => chunk.Contains(i.Id)).Select(i => new { i.Id, i.Currency }).ToDictionaryAsync(i => i.Id, i => i.Currency, cancellationToken);
            var oldest = chunk.Min(id => screen.YearEnds[id].Min(y => y.PeriodEnd)).AddDays(-YearEndCloses.MaxDaysBefore);
            var bars = await db.MarketDailyBars.AsNoTracking()
                .Where(b => chunk.Contains(b.InstrumentId) && b.BarDate >= oldest)
                .OrderBy(b => b.InstrumentId).ThenBy(b => b.BarDate)
                .Select(b => new { b.InstrumentId, b.BarDate, b.Close, b.Currency })
                .ToListAsync(cancellationToken);
            foreach (var group in bars.GroupBy(b => b.InstrumentId))
            {
                var picked = YearEndCloses.Pick(screen.YearEnds[group.Key], [.. group.Select(b => (b.BarDate, b.Close, b.Currency ?? currencies.GetValueOrDefault(group.Key) ?? string.Empty))]);
                if (picked.Count > 0)
                {
                    result[group.Key] = picked;
                }
            }
        }

        return result;
    }

    public static Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction> BeginSnapshotAsync(MottainaiDbContext db, CancellationToken cancellationToken) =>
        db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
}

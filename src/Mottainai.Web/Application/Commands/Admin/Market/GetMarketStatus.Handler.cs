using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Commands.Market;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed class GetMarketStatusHandler(IAppDbContext db, IMarketSettings settings) : IRequestHandler<GetMarketStatus, ValueTask<MarketStatusDto>>
{
    public async ValueTask<MarketStatusDto> Handle(GetMarketStatus request, CancellationToken cancellationToken)
    {
        var sources = await db.MarketSourceHealth.AsNoTracking().OrderBy(s => s.Source)
            .Select(s => new MarketSourceStatusDto(s.Source, s.LastSuccessAt, s.LastFailureAt, s.LastErrorCode, s.ConsecutiveFailures)).ToListAsync(cancellationToken);
        var perClass = await db.MarketInstruments.AsNoTracking().Where(i => i.IsActive).GroupBy(i => i.AssetClass).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        var counts = Enum.GetValues<AssetClass>().ToDictionary(c => InstrumentMapper.ClassName(c), c => perClass.Where(p => p.Key == c).Sum(p => p.Count), StringComparer.Ordinal);
        var issues = await MarketIssues.UnclassifiedQuery(db).CountAsync(cancellationToken) + await MarketIssues.NoSymbolQuery(db).CountAsync(cancellationToken);

        return new MarketStatusDto(sources, counts, settings.AllowPersonalUseSources, issues, await CoverageAsync(cancellationToken));
    }

    private const int CoreYears = 4;

    private async Task<IReadOnlyList<FundamentalsCoverageDto>> CoverageAsync(CancellationToken cancellationToken)
    {
        var stocks = await db.MarketInstruments.AsNoTracking().Where(i => i.IsActive && i.AssetClass == AssetClass.Stock).Select(i => new { i.Id, i.Region, i.SecurityType, i.OfficialCompanyId }).ToListAsync(cancellationToken);
        var withSymbol = (await db.InstrumentSymbols.AsNoTracking().Where(s => s.Provider == MarketIssues.Provider).Select(s => s.InstrumentId).ToListAsync(cancellationToken)).ToHashSet();
        var snapshots = (await db.FundamentalSnapshots.AsNoTracking().Select(s => new { s.InstrumentId, s.MarketCapEur, s.SourceIndustry }).ToListAsync(cancellationToken))
            .GroupBy(s => s.InstrumentId).ToDictionary(g => g.Key, g => g.First());
        var classified = (await db.InstrumentClassifications.AsNoTracking().Select(c => c.InstrumentId).ToListAsync(cancellationToken)).ToHashSet();
        var yearCounts = await db.FundamentalYears.AsNoTracking().Where(y => y.SupersededAt == null).GroupBy(y => new { y.InstrumentId, y.CompanyId, y.Source }).Select(g => new { g.Key.InstrumentId, g.Key.CompanyId, g.Key.Source, Years = g.Count() }).ToListAsync(cancellationToken);
        var sources = yearCounts.Select(y => y.Source).Append("yahoo-fundamentals").Distinct().Order(StringComparer.Ordinal).ToList();
        var min = settings.FundamentalsMinMarketCapEur;

        return [.. stocks.GroupBy(s => s.Region).OrderBy(g => g.Key is null ? 1 : 0).ThenBy(g => g.Key?.ToString(), StringComparer.Ordinal).Select(g =>
        {
            var ids = g.Select(s => s.Id).ToHashSet();
            // Official accounts belong to the company: a stock reads them through its link, and two share classes of one company count once each as stocks but read the same years.
            var companies = g.Where(s => s.OfficialCompanyId is not null).GroupBy(s => s.OfficialCompanyId!.Value).ToDictionary(c => c.Key, c => c.Count());
            var inUniverse = g.Count(s => snapshots.TryGetValue(s.Id, out var snap)
                && FundamentalsUniverse.Includes(new FundamentalsCandidate(s.Id, "x", true, AssetClass.Stock, s.Region, s.SecurityType, snap.MarketCapEur, null, null, null, null, snap.SourceIndustry), min, []));

            return new FundamentalsCoverageDto(
                g.Key?.ToString() ?? string.Empty,
                ids.Count,
                ids.Count(withSymbol.Contains),
                g.Count(s => snapshots.TryGetValue(s.Id, out var snap) && snap.MarketCapEur is not null),
                inUniverse,
                ids.Count(id => !classified.Contains(id)),
                sources.ToDictionary(
                    source => source,
                    source => yearCounts.Where(y => y.Source == source && y.Years >= CoreYears).Sum(y =>
                        y.InstrumentId is { } instrumentId ? (ids.Contains(instrumentId) ? 1 : 0) : y.CompanyId is { } companyId && companies.TryGetValue(companyId, out var stocksOfCompany) ? stocksOfCompany : 0),
                    StringComparer.Ordinal));
        })];
    }
}

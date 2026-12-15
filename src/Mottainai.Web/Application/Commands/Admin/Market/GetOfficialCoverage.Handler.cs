using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed class GetOfficialCoverageHandler(IAppDbContext db) : IRequestHandler<GetOfficialCoverage, ValueTask<OfficialCoverageDto>>
{
    private static readonly int[] Thresholds = [4, 5, 10];

    public async ValueTask<OfficialCoverageDto> Handle(GetOfficialCoverage request, CancellationToken cancellationToken)
    {
        var companies = await db.OfficialCompanies.AsNoTracking()
            .Select(c => new { c.Id, c.Source, c.Region, c.Name, c.Identifier, c.PendingIfrsMap, c.SizeBasis, c.SizeEur })
            .ToListAsync(cancellationToken);
        var linked = await db.MarketInstruments.AsNoTracking().Where(i => i.OfficialCompanyId != null)
            .Select(i => new { i.Id, i.Key, CompanyId = i.OfficialCompanyId!.Value }).ToListAsync(cancellationToken);
        var linkedCompanies = linked.Select(l => l.CompanyId).ToHashSet();
        var official = (await db.FundamentalYears.AsNoTracking().Where(y => y.SupersededAt == null && y.CompanyId != null).WithoutNotes().ToListAsync(cancellationToken))
            .GroupBy(y => y.CompanyId!.Value).ToDictionary(g => g.Key, g => AnnualAccountsView.PreferredPerYear(g));

        string Region(HomeRegion? region) => region?.ToString() ?? string.Empty;
        var rows = companies.Where(c => official.ContainsKey(c.Id)).GroupBy(c => (c.Source, Region: Region(c.Region)))
            .OrderBy(g => g.Key.Source, StringComparer.Ordinal).ThenBy(g => g.Key.Region, StringComparer.Ordinal)
            .Select(g =>
            {
                var years = g.Select(c => official[c.Id]).ToList();

                return new OfficialCoverageRowDto(
                    g.Key.Source,
                    g.Key.Region,
                    g.Count(),
                    g.Count(c => linkedCompanies.Contains(c.Id)),
                    g.Count(c => c.PendingIfrsMap),
                    years.Count(y => y.Count >= Thresholds[0]),
                    years.Count(y => y.Count >= Thresholds[1]),
                    years.Count(y => y.Count >= Thresholds[2]),
                    FundamentalFigures.All.ToDictionary(f => f, f => years.Count(y => y[^1].Figure(f) is not null), StringComparer.Ordinal));
            }).ToList();

        var unlinked = companies.Where(c => !linkedCompanies.Contains(c.Id) && c.SizeEur is not null).GroupBy(c => (c.Source, Region: Region(c.Region)))
            .SelectMany(g => g.OrderByDescending(c => c.SizeEur).ThenBy(c => c.Identifier, StringComparer.Ordinal).Take(GetOfficialCoverage.UnlinkedPerRegion))
            .OrderBy(c => c.Source, StringComparer.Ordinal).ThenBy(c => Region(c.Region), StringComparer.Ordinal).ThenByDescending(c => c.SizeEur)
            .Select(c => new UnlinkedCompanyDto(c.Source, Region(c.Region), c.Name, c.Identifier, c.SizeBasis, c.SizeEur)).ToList();

        var progress = await db.OfficialSourceStates.AsNoTracking().OrderBy(s => s.Source)
            .Select(s => new OfficialSourceProgressDto(s.Source, s.BulkReadAt, s.BulkStartedAt != null, s.IndexThrough, s.IndexCursorAt)).ToListAsync(cancellationToken);

        return new OfficialCoverageDto(rows, unlinked, progress, await CompareAsync(linked.Select(l => (l.Id, l.Key, l.CompanyId)).ToList(), official, cancellationToken), await CountriesAsync(official, cancellationToken));
    }

    /// <summary>The European stocks by country: how many reach an official company and its years, and how many rest on Yahoo alone (the countries the register does not list are marked).</summary>
    private async Task<IReadOnlyList<CountryCoverageDto>> CountriesAsync(Dictionary<Guid, List<MarketFundamentalYear>> official, CancellationToken cancellationToken)
    {
        var stocks = await db.MarketInstruments.AsNoTracking().Where(i => i.IsActive && i.AssetClass == AssetClass.Stock && i.Region == HomeRegion.Europe)
            .Select(i => new { i.Id, i.Country, i.OfficialCompanyId }).ToListAsync(cancellationToken);
        var yahoo = (await db.FundamentalYears.AsNoTracking().Where(y => y.SupersededAt == null && y.InstrumentId != null && y.Source == AccountSources.Yahoo).Select(y => y.InstrumentId!.Value).Distinct().ToListAsync(cancellationToken)).ToHashSet();

        return [.. stocks.GroupBy(s => s.Country ?? string.Empty).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g =>
        {
            int Years(Guid? company) => company is { } id && official.TryGetValue(id, out var list) ? list.Count : 0;

            return new CountryCoverageDto(
                g.Key,
                g.Count(),
                g.Count(s => s.OfficialCompanyId is not null),
                g.Count(s => Years(s.OfficialCompanyId) >= 1),
                g.Count(s => Years(s.OfficialCompanyId) >= 4),
                g.Count(s => Years(s.OfficialCompanyId) == 0 && yahoo.Contains(s.Id)),
                EsefCountries.NotOnTheRegister.Contains(g.Key));
        })];
    }

    private async Task<SourceComparisonDto> CompareAsync(
        List<(Guid Id, string Key, Guid CompanyId)> linked,
        Dictionary<Guid, List<MarketFundamentalYear>> official,
        CancellationToken cancellationToken)
    {
        var ids = linked.Where(l => official.ContainsKey(l.CompanyId)).Select(l => (Guid?)l.Id).ToList();
        var yahoo = new List<MarketFundamentalYear>();
        foreach (var chunk in ids.Chunk(2000))
        {
            var part = chunk.ToList();
            yahoo.AddRange(await db.FundamentalYears.AsNoTracking().Where(y => y.SupersededAt == null && y.Source == AccountSources.Yahoo && part.Contains(y.InstrumentId)).WithoutNotes().ToListAsync(cancellationToken));
        }

        var byInstrument = yahoo.GroupBy(y => y.InstrumentId!.Value).ToDictionary(g => g.Key, g => g.ToList());
        var pairs = new List<(string Key, MarketFundamentalYear Yahoo, MarketFundamentalYear Official)>();
        foreach (var (id, key, companyId) in linked.OrderBy(l => l.Key, StringComparer.Ordinal))
        {
            if (!byInstrument.TryGetValue(id, out var own) || !official.TryGetValue(companyId, out var theirs))
            {
                continue;
            }

            foreach (var y in own)
            {
                if (theirs.FirstOrDefault(o => o.FiscalYear == y.FiscalYear) is { } match)
                {
                    pairs.Add((key, y, match));
                }
            }
        }

        var result = YahooComparison.Compare(pairs);

        return new SourceComparisonDto(
            YahooComparison.Tolerance,
            [.. result.Figures.Select(f => new FigureAgreementDto(f.Figure, f.Pairs, f.Within))],
            [.. result.Worst.Select(w => new FigureDifferenceDto(w.InstrumentKey, w.FiscalYear, w.Figure, Math.Round(w.Relative, 4, MidpointRounding.AwayFromZero)))]);
    }
}

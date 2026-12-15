using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Mottainai.Web.Application.Commands.Market.Checks;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Application.Market.Classification;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Application.Investment;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Market;

public sealed class SearchInstrumentsHandler(IAppDbContext db, TimeProvider clock, IMemoryCache cache) : IRequestHandler<SearchInstruments, ValueTask<Result<InstrumentPageDto>>>
{
    public const int MaxPageSize = 100;
    /// <summary>Keeps the offset far from int overflow (a larger one is never a real scroll).</summary>
    public const int MaxPage = 100_000;
    public const string ScreenFilter = "met";
    private const int MaxTokens = 5;
    private const int MaxTokenLength = 40;

    public async ValueTask<Result<InstrumentPageDto>> Handle(SearchInstruments request, CancellationToken cancellationToken)
    {
        AssetClass? type = null;
        if (!string.IsNullOrWhiteSpace(request.Type) && !string.Equals(request.Type, "all", StringComparison.OrdinalIgnoreCase))
        {
            if (!Enum.TryParse<AssetClass>(request.Type, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
            {
                return Result.Fail<InstrumentPageDto>(ErrorKind.Invalid, "invalid-type");
            }

            type = parsed;
        }

        if (request.Page < 1 || request.Page > MaxPage || request.PageSize < 1 || request.PageSize > MaxPageSize)
        {
            return Result.Fail<InstrumentPageDto>(ErrorKind.Invalid, "invalid-page");
        }

        // Region, sector and industry narrow the explorer to stocks (they are keys of the taxonomy and of the home regions, never free text).
        HomeRegion? region = null;
        if (!string.IsNullOrEmpty(request.Region))
        {
            if (!Enum.TryParse<HomeRegion>(request.Region, ignoreCase: false, out var parsedRegion) || !Enum.IsDefined(parsedRegion))
            {
                return Result.Fail<InstrumentPageDto>(ErrorKind.Invalid, "invalid-region");
            }

            region = parsedRegion;
        }

        var taxonomy = Taxonomy.Current;
        string? sector = null;
        string? industry = null;
        if (!string.IsNullOrEmpty(request.Sector))
        {
            if (!taxonomy.IsSector(request.Sector))
            {
                return Result.Fail<InstrumentPageDto>(ErrorKind.Invalid, "invalid-sector");
            }

            sector = request.Sector;
        }

        if (!string.IsNullOrEmpty(request.Industry))
        {
            // The industry says its sector; one that belongs to another sector than the one asked for is a mistake, not an empty answer.
            if (!taxonomy.IsIndustry(request.Industry) || (sector is not null && taxonomy.SectorOf(request.Industry) != sector))
            {
                return Result.Fail<InstrumentPageDto>(ErrorKind.Invalid, "invalid-industry");
            }

            industry = request.Industry;
            sector = taxonomy.SectorOf(industry);
        }

        if (!string.IsNullOrEmpty(request.Screen) && request.Screen != ScreenFilter)
        {
            return Result.Fail<InstrumentPageDto>(ErrorKind.Invalid, "invalid-screen");
        }

        var query = db.MarketInstruments.AsNoTracking().Where(i => i.IsActive);
        foreach (var token in SearchText.Normalise(request.Query).Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(MaxTokens))
        {
            var part = token.Length > MaxTokenLength ? token[..MaxTokenLength] : token;
            query = query.Where(i => i.SearchText.Contains(part));
        }

        if (request.Derivatives)
        {
            query = query.Where(i => i.Derivatives.Length > 0);
        }

        // The warning-check filters (INV-7) come before the counts, so the chips still add up to "all".
        if (request.NoAlerts)
        {
            query = query.Where(i => !db.InstrumentChecks.Any(c => c.InstrumentId == i.Id && c.Level == CheckSummaries.AlertLevel));
        }

        if (request.NoDebtAlerts)
        {
            query = query.Where(i => !db.InstrumentChecks.Any(c => c.InstrumentId == i.Id && c.Level == CheckSummaries.AlertLevel && CheckSummaries.DebtKeys.Contains(c.CheckKey)));
        }

        // "Meets the initial screen" (INV-7b): all nine criteria met (the method is not meant for banks and insurers, which have criteria that do not apply, so they never pass). It reads the screen's own table, so it never touches what counts as an alert above.
        if (request.Screen == ScreenFilter)
        {
            query = query.Where(i => db.InstrumentScreens.Any(s => s.InstrumentId == i.Id && s.Met == ScreenKeys.All.Count));
        }

        if (region is { } wanted)
        {
            query = query.Where(i => i.Region == wanted);
        }

        // The sector goes with an industry too, so the (sector, industry) index serves the filter.
        if (industry is not null)
        {
            query = query.Where(i => db.InstrumentClassifications.Any(c => c.InstrumentId == i.Id && c.SectorKey == sector && c.IndustryKey == industry));
        }
        else if (sector is not null)
        {
            query = query.Where(i => db.InstrumentClassifications.Any(c => c.InstrumentId == i.Id && c.SectorKey == sector));
        }

        // "In focus" is the global list of the latest run (with its cap per sector), not "rank 30 or better": it is read from the same code as the page of the list.
        var focus = await GlobalFocus.LatestAsync(db, cache, cancellationToken);
        if (request.InFocus)
        {
            var inFocus = focus?.Ranks.Keys.ToList() ?? [];
            query = query.Where(i => inFocus.Contains(i.Id));
        }

        var perClass = await query.GroupBy(i => i.AssetClass).Select(g => new { Class = g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal) { ["all"] = perClass.Sum(c => c.Count) };
        foreach (var value in Enum.GetValues<AssetClass>())
        {
            counts[InstrumentMapper.ClassName(value)] = perClass.Where(c => c.Class == value).Sum(c => c.Count);
        }

        var filtered = type is { } t ? query.Where(i => i.AssetClass == t) : query;
        var rows = await filtered
            .OrderBy(i => i.PopularityRank == null).ThenBy(i => i.PopularityRank).ThenBy(i => i.Name).ThenBy(i => i.Key)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);

        var total = type is { } selected ? counts[InstrumentMapper.ClassName(selected)] : counts["all"];

        // One query each over the page's ids, from stored data only: a search never fetches a quote (INV-1: no bulk loads) and never reads another family's analyses.
        var ids = rows.Select(r => r.Id).ToList();
        var quotes = await db.MarketQuotes.AsNoTracking().Where(q => ids.Contains(q.InstrumentId)).ToDictionaryAsync(q => q.InstrumentId, cancellationToken);
        var marks = await AnalysisMarks.LoadAsync(db, clock, [.. rows.Select(r => (r.Id, r.AssetClass))], cancellationToken);
        var classes = await db.InstrumentClassifications.AsNoTracking().Where(c => ids.Contains(c.InstrumentId)).ToDictionaryAsync(c => c.InstrumentId, cancellationToken);
        var stockIds = rows.Where(r => r.AssetClass == AssetClass.Stock).Select(r => r.Id).ToList();
        var checks = await CheckSummaries.LoadAsync(db, stockIds, cancellationToken);
        var screens = await db.InstrumentScreens.AsNoTracking().Where(s => stockIds.Contains(s.InstrumentId)).ToDictionaryAsync(s => s.InstrumentId, cancellationToken);

        var items = rows.Select(r =>
        {
            var quote = quotes.GetValueOrDefault(r.Id);
            var classification = classes.GetValueOrDefault(r.Id);
            return InstrumentMapper.Summary(r) with
            {
                SectorKey = classification?.SectorKey,
                IndustryKey = classification?.IndustryKey,
                Checks = checks.GetValueOrDefault(r.Id),
                Screen = screens.TryGetValue(r.Id, out var screen) ? CheckMapper.ScreenCounts(screen) : null,
                LastQuote = quote is null ? null : new QuoteSummaryDto(quote.Price, quote.ChangePercent, quote.Currency, quote.Source, quote.FetchedAt, quote.MarketTime),
                Analysis = marks.GetValueOrDefault(r.Id),
                Focus = focus is not null && focus.Ranks.TryGetValue(r.Id, out var place) ? new FocusMarkDto(place, focus.RunId) : null,
            };
        }).ToList();

        return Result.Ok(new InstrumentPageDto(items, total, counts));
    }
}

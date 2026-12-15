using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Commands.Investment;
using Mottainai.Web.Application.Commands.Market.Checks;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Investment;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Market;

public sealed class SearchInstrumentsHandler(IAppDbContext db, TimeProvider clock) : IRequestHandler<SearchInstruments, ValueTask<Result<InstrumentPageDto>>>
{
    public const int MaxPageSize = 100;
    /// <summary>Keeps the offset far from int overflow (a larger one is never a real scroll).</summary>
    public const int MaxPage = 100_000;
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
        var latest = await db.InstrumentAnalyses.AsNoTracking()
            .Where(a => ids.Contains(a.InstrumentId) && a.DeletedAt == null && a.Version == db.InstrumentAnalyses.Where(x => x.InstrumentId == a.InstrumentId && x.DeletedAt == null).Max(x => x.Version))
            .Select(a => new { a.InstrumentId, a.CreatedAt, a.AssetClass })
            .ToDictionaryAsync(a => a.InstrumentId, cancellationToken);
        var classes = await db.InstrumentClassifications.AsNoTracking().Where(c => ids.Contains(c.InstrumentId)).ToDictionaryAsync(c => c.InstrumentId, cancellationToken);
        var checks = await CheckSummaries.LoadAsync(db, rows.Where(r => r.AssetClass == AssetClass.Stock).Select(r => r.Id).ToList(), cancellationToken);
        var zone = latest.Count > 0 ? await AnalysisFreshness.ZoneAsync(db, cancellationToken) : string.Empty;
        var now = clock.GetUtcNow();

        var items = rows.Select(r =>
        {
            var quote = quotes.GetValueOrDefault(r.Id);
            var mark = latest.GetValueOrDefault(r.Id);
            var sector = classes.GetValueOrDefault(r.Id);
            return InstrumentMapper.Summary(r) with
            {
                SectorKey = sector?.SectorKey,
                IndustryKey = sector?.IndustryKey,
                Checks = checks.GetValueOrDefault(r.Id),
                LastQuote = quote is null ? null : new QuoteSummaryDto(quote.Price, quote.ChangePercent, quote.Currency, quote.Source, quote.FetchedAt, quote.MarketTime),
                Analysis = mark is null ? null : new AnalysisMarkDto(mark.CreatedAt, AnalysisFreshness.OutOfDateReason(mark.CreatedAt, mark.AssetClass, r.AssetClass, zone, now) is not null),
            };
        }).ToList();

        return Result.Ok(new InstrumentPageDto(items, total, counts));
    }
}

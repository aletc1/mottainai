using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Commands.Market.Checks;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Investment;
using Mottainai.Web.Application.Market.Funnel;

namespace Mottainai.Web.Application.Commands.Market.Funnel;

public sealed class GetFocusListHandler(IAppDbContext db, TimeProvider clock) : IRequestHandler<GetFocusList, ValueTask<Result<FocusListDto>>>
{
    public async ValueTask<Result<FocusListDto>> Handle(GetFocusList request, CancellationToken cancellationToken)
    {
        if (!FocusScope.TryParse(request.Scope ?? FocusScope.Global, out var scope))
        {
            return Result.Fail<FocusListDto>(ErrorKind.Invalid, "invalid-scope");
        }

        var run = await FunnelReader.ResolveRunAsync(db, request.Run, cancellationToken);
        if (run is null)
        {
            return Result.Fail<FocusListDto>(ErrorKind.NotFound, request.Run is null ? "no-funnel-run" : "run-not-found");
        }

        var p = FunnelReader.ParametersOf(run);
        var companies = await FunnelReader.CompaniesAsync(db, run.Id, cancellationToken);
        var members = await FunnelReader.IndexMembersAsync(db, scope, cancellationToken);
        var list = FocusLists.Build(companies, scope, p, members);
        var ids = list.Items.Select(i => i.InstrumentId).ToList();

        var rows = await (from e in db.FunnelEvaluations.AsNoTracking().Where(e => e.RunId == run.Id && ids.Contains(e.InstrumentId))
                          join i in db.MarketInstruments.AsNoTracking() on e.InstrumentId equals i.Id
                          select new { Row = e, i.Key, i.Name, i.Isin, Ticker = i.DisplayTicker, i.LogoUrl, i.AssetClass }).ToDictionaryAsync(r => r.Row.InstrumentId, cancellationToken);
        var moves = (await FunnelReader.MovementsAsync(db, run, scope, cancellationToken)).Where(m => ids.Contains(m.InstrumentId)).ToDictionary(m => m.InstrumentId);
        var names = rows.ToDictionary(r => r.Key, r => (r.Value.Key, r.Value.Name));
        var standings = await FunnelReader.StandingsAsync(db, run, [.. rows.Values.Select(r => (r.Row.InstrumentId, r.Row.Region?.ToString()))], cancellationToken);

        var checks = await CheckSummaries.LoadAsync(db, ids, cancellationToken);
        var marks = request.WithAnalysisMarks
            ? await AnalysisMarks.LoadAsync(db, clock, [.. rows.Values.Select(r => (r.Row.InstrumentId, r.AssetClass))], cancellationToken)
            : [];
        var pricedAt = await PriceDatesAsync(run.Id, ids, cancellationToken);
        var items = list.Items.Select(item =>
        {
            var r = rows[item.InstrumentId];
            var valuation = FunnelJson.Read<ValuationRange>(r.Row.Valuation);
            var (global, region) = standings[item.InstrumentId];

            return new FocusItemDto(
                item.ScopeRank, item.GlobalRank, r.Key, r.Name, r.Isin, r.Ticker, r.LogoUrl, r.Row.Region?.ToString(), r.Row.Country, r.Row.SectorKey, r.Row.IndustryKey,
                r.Row.Score ?? 0m, r.Row.QualityPct ?? 0m, r.Row.PricePct ?? 0m, valuation?.Position, valuation?.ImpliedReturn, valuation?.Reason is null ? valuation?.Currency : null,
                RangeOf(valuation), pricedAt.GetValueOrDefault(item.InstrumentId),
                moves.TryGetValue(item.InstrumentId, out var m) ? FocusRows.Movement(m, names) : null, global, region, checks.GetValueOrDefault(item.InstrumentId), marks.GetValueOrDefault(item.InstrumentId));
        }).ToList();

        // A filter hides what is known to have an alert; a company with no stored checks is not hidden. Ranks stay as they are.
        var shown = items.Where(i => !(request.NoAlerts && i.Checks?.Total.Alerts > 0) && !(request.NoDebtAlerts && i.Checks?.PerQuestion.GetValueOrDefault("debt")?.Alerts > 0)).ToList();

        return Result.Ok(new FocusListDto(FunnelReader.Info(run), FunnelReader.Data(run), scope.Text, p.FocusSize, scope.IsGlobal ? p.MaxPerSectorGlobal : 0, list.UncappedRanks.Count, shown, items.Count - shown.Count));
    }

    /// <summary>The range as the list draws it; none when the stored valuation has a reason instead of values.</summary>
    private static FocusRangeDto? RangeOf(ValuationRange? v) =>
        v is { Available: true, Pessimistic: { } low, Base: { } mid, Optimistic: { } high } ? new FocusRangeDto(low.Value, mid.Value, high.Value, v.Price, v.Currency) : null;

    /// <summary>The date of the price each company was valued at, from the run's stored inputs. A run past retention has none: the page then falls back to the run's date for the region.</summary>
    private async Task<Dictionary<Guid, DateTimeOffset>> PriceDatesAsync(Guid runId, List<Guid> ids, CancellationToken cancellationToken)
    {
        var rows = await db.FunnelMetrics.AsNoTracking().Where(m => m.RunId == runId && ids.Contains(m.InstrumentId)).Select(m => new { m.InstrumentId, m.Metrics }).ToListAsync(cancellationToken);
        var result = new Dictionary<Guid, DateTimeOffset>();
        foreach (var row in rows)
        {
            if (FunnelJson.Read<FunnelMetrics>(row.Metrics)?.PriceAt is { } at)
            {
                result[row.InstrumentId] = at;
            }
        }

        return result;
    }
}

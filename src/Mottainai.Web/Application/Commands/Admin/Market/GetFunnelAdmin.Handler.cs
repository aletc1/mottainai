using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market.Funnel;

namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed class GetFunnelAdminHandler(IAppDbContext db) : IRequestHandler<GetFunnelAdmin, ValueTask<Result<FunnelAdminDto>>>
{
    public async ValueTask<Result<FunnelAdminDto>> Handle(GetFunnelAdmin request, CancellationToken cancellationToken)
    {
        var runs = await db.FunnelRuns.AsNoTracking().OrderByDescending(r => r.AsOf).ThenByDescending(r => r.Id).Take(GetFunnelAdmin.Runs).ToListAsync(cancellationToken);
        var list = runs.Select(r => new FunnelAdminRunDto(r.Id, r.AsOf, r.ParamsVersion, r.Evaluated, r.Scored, r.DurationMs)).ToList();
        var selected = request.Run is { } id ? await db.FunnelRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, cancellationToken) : runs.FirstOrDefault();
        if (request.Run is not null && selected is null)
        {
            return Result.Fail<FunnelAdminDto>(ErrorKind.NotFound, "run-not-found");
        }

        if (selected is null)
        {
            return Result.Ok(new FunnelAdminDto(list, null));
        }

        var previous = await FunnelReader.PreviousAsync(db, selected, cancellationToken);
        var regions = FunnelReader.ParametersOf(selected).RankedRegions;
        var top = new List<FunnelTopDto>();
        foreach (var region in regions.Order())
        {
            var items = await (from e in db.FunnelEvaluations.AsNoTracking().Where(e => e.RunId == selected.Id && e.Region == region && e.GlobalRank != null).OrderBy(e => e.GlobalRank).Take(GetFunnelAdmin.TopPerRegion)
                               join i in db.MarketInstruments.AsNoTracking() on e.InstrumentId equals i.Id
                               orderby e.GlobalRank
                               select new { Rank = e.GlobalRank!.Value, i.Key, i.Name, Score = e.Score ?? 0m }).ToListAsync(cancellationToken);
            top.Add(new FunnelTopDto(region.ToString(), [.. items.Select((x, n) => new FunnelTopItemDto(n + 1, x.Key, x.Name, x.Score))]));
        }

        return Result.Ok(new FunnelAdminDto(list, new FunnelAdminDetailDto(
            selected.Id,
            selected.AsOf,
            selected.ParamsVersion,
            selected.ParamsHash,
            previous is not null && previous.ParamsHash != selected.ParamsHash,
            FunnelReader.ParametersOf(selected).Materialised(),
            FunnelJson.Read<SortedDictionary<string, RegionAsOf>>(selected.FundamentalsAsOf) ?? [],
            FunnelJson.Read<SortedDictionary<string, RegionAsOf>>(selected.PricesAsOf) ?? [],
            FunnelJson.Read<FunnelCounts>(selected.Counts) ?? new FunnelCounts([], []),
            top)));
    }
}

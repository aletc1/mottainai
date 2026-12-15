using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Market.Funnel;

public sealed class GetInstrumentFunnelHandler(IAppDbContext db) : IRequestHandler<GetInstrumentFunnel, ValueTask<Result<InstrumentFunnelDto>>>
{
    private const int HistoryRuns = 12;

    public async ValueTask<Result<InstrumentFunnelDto>> Handle(GetInstrumentFunnel request, CancellationToken cancellationToken)
    {
        var instrument = MarketKeys.IsValid(request.Key) ? await db.MarketInstruments.AsNoTracking().FirstOrDefaultAsync(i => i.Key == request.Key, cancellationToken) : null;
        if (instrument is null)
        {
            return Result.Fail<InstrumentFunnelDto>(ErrorKind.NotFound, "instrument-not-found");
        }

        var run = await FunnelReader.ResolveRunAsync(db, request.Run, cancellationToken);
        if (run is null)
        {
            return Result.Fail<InstrumentFunnelDto>(ErrorKind.NotFound, request.Run is null ? "no-funnel-run" : "run-not-found");
        }

        var e = await db.FunnelEvaluations.AsNoTracking().FirstOrDefaultAsync(x => x.RunId == run.Id && x.InstrumentId == instrument.Id, cancellationToken);
        if (e is null)
        {
            // A stock of a region the run does not rank is not an error of the stock: the page says the region does not enter the screen yet.
            var ranked = FunnelReader.ParametersOf(run).RankedRegions;
            var unranked = instrument.AssetClass == AssetClass.Stock && instrument.Region is { } home && !ranked.Contains(home);

            return Result.Fail<InstrumentFunnelDto>(ErrorKind.NotFound, unranked ? "region-not-ranked" : "not-evaluated");
        }

        var metrics = await db.FunnelMetrics.AsNoTracking().Where(m => m.RunId == run.Id && m.InstrumentId == instrument.Id).Select(m => m.Metrics).FirstOrDefaultAsync(cancellationToken);
        var history = await (from x in db.FunnelEvaluations.AsNoTracking().Where(x => x.InstrumentId == instrument.Id)
                             join r in db.FunnelRuns.AsNoTracking() on x.RunId equals r.Id
                             orderby r.AsOf descending, r.Id descending
                             select new FunnelStepDto(r.AsOf, x.Stage, x.Reason, x.FailedRule, x.GlobalRank)).Take(HistoryRuns).ToListAsync(cancellationToken);
        var standings = await FunnelReader.StandingsAsync(db, run, [(instrument.Id, e.Region?.ToString())], cancellationToken);
        var (global, region) = standings[instrument.Id];

        return Result.Ok(new InstrumentFunnelDto(
            FunnelReader.Info(run), FunnelReader.Data(run), instrument.Key, instrument.Name, e.Region?.ToString(), e.Country, e.SectorKey, e.IndustryKey, e.ClassificationOrigin?.ToString(),
            e.Stage, e.Reason, e.FailedRule, e.FailedValue,
            new FunnelRatiosDto(e.Quality, e.FcfYield, e.EvEbitda, e.NetDebtEbitda, e.ShareGrowth, e.Pe, e.FcfCv, e.QualityPct, e.FcfYieldPct, e.EvEbitdaPct, e.PricePct, e.Score, e.PeerLevel),
            e.GlobalRank, FunnelJson.Read<ValuationRange>(e.Valuation), FunnelJson.Read<FunnelMetrics>(metrics), global, region, history));
    }
}

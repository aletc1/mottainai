using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Market.Funnel;

public sealed class GetSectorComparisonHandler(IAppDbContext db) : IRequestHandler<GetSectorComparison, ValueTask<Result<SectorComparisonDto>>>
{
    public async ValueTask<Result<SectorComparisonDto>> Handle(GetSectorComparison request, CancellationToken cancellationToken)
    {
        var instrument = MarketKeys.IsValid(request.Key) ? await db.MarketInstruments.AsNoTracking().FirstOrDefaultAsync(i => i.Key == request.Key, cancellationToken) : null;
        if (instrument is null)
        {
            return Result.Fail<SectorComparisonDto>(ErrorKind.NotFound, "instrument-not-found");
        }

        var run = await FunnelReader.ResolveRunAsync(db, request.Run, cancellationToken);
        if (run is null)
        {
            return Result.Fail<SectorComparisonDto>(ErrorKind.NotFound, request.Run is null ? "no-funnel-run" : "run-not-found");
        }

        var own = await db.FunnelEvaluations.AsNoTracking().FirstOrDefaultAsync(x => x.RunId == run.Id && x.InstrumentId == instrument.Id, cancellationToken);
        if (own is null)
        {
            return Result.Fail<SectorComparisonDto>(ErrorKind.NotFound, "not-evaluated");
        }

        if (own.SectorKey is null)
        {
            return Result.Ok(new SectorComparisonDto(FunnelReader.Info(run), instrument.Key, null, 0, "none", []));
        }

        // Companies of the sector that got far enough to have figures; with fewer than MinPeers the comparison is against every company in the run, as the percentiles are.
        var p = FunnelReader.ParametersOf(run);
        var sector = await db.FunnelEvaluations.AsNoTracking().Where(x => x.RunId == run.Id && x.SectorKey == own.SectorKey && x.Stage >= 2).ToListAsync(cancellationToken);
        var level = sector.Count >= p.MinPeers ? "sector" : "all";
        var peers = level == "sector" ? sector : await db.FunnelEvaluations.AsNoTracking().Where(x => x.RunId == run.Id && x.Stage >= 2).ToListAsync(cancellationToken);

        SectorFigureDto Figure(string name, Func<MarketFunnelEvaluation, decimal?> get)
        {
            var values = peers.Select(get).Where(v => v is not null).Select(v => v!.Value).Order().ToList();

            return values.Count == 0
                ? new SectorFigureDto(name, get(own), null, null, null, 0)
                : new SectorFigureDto(name, get(own), DecimalMath.Quantile(values, 0.5m), DecimalMath.Quantile(values, 0.25m), DecimalMath.Quantile(values, 0.75m), values.Count);
        }

        return Result.Ok(new SectorComparisonDto(
            FunnelReader.Info(run),
            instrument.Key,
            own.SectorKey,
            peers.Count,
            level,
            [
                Figure("quality", x => x.Quality),
                Figure("fcfYield", x => x.FcfYield),
                Figure("evEbitda", x => x.EvEbitda),
                Figure("netDebtEbitda", x => x.NetDebtEbitda),
                Figure("shareGrowth", x => x.ShareGrowth),
                Figure("pe", x => x.Pe),
            ]));
    }
}

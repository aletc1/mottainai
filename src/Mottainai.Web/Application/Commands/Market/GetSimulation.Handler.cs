using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Market;

public sealed class GetSimulationHandler(IAppDbContext db, IInstrumentDataLoader loader) : IRequestHandler<GetSimulation, ValueTask<Result<SimulationDto>>>
{
    public const decimal MaxInitial = 10_000_000m;
    public const decimal MaxMonthly = 1_000_000m;
    public const int MaxYears = 30;

    public async ValueTask<Result<SimulationDto>> Handle(GetSimulation request, CancellationToken cancellationToken)
    {
        if (request.Initial is < 0 or > MaxInitial || request.Monthly is < 0 or > MaxMonthly || request.Initial + request.Monthly <= 0 || request.Years is < 1 or > MaxYears)
        {
            return Result.Fail<SimulationDto>(ErrorKind.Invalid, "invalid-simulation");
        }

        if (!MarketSeries.TryParseBasis(request.Basis, out var basis))
        {
            return Result.Fail<SimulationDto>(ErrorKind.Invalid, "invalid-basis");
        }

        if (!DisplayCurrencies.TryParse(request.Currency, out var display))
        {
            return Result.Fail<SimulationDto>(ErrorKind.Invalid, "invalid-currency");
        }

        var instrument = MarketKeys.IsValid(request.Key) ? await db.MarketInstruments.AsNoTracking().FirstOrDefaultAsync(i => i.Key == request.Key, cancellationToken) : null;
        if (instrument is null || !AssetPageBlocks.For(instrument.AssetClass).Contains(PageBlock.Simulator))
        {
            return Result.Fail<SimulationDto>(ErrorKind.NotFound, "instrument-not-found");
        }

        await loader.EnsureHistoryAsync(instrument.Id, cancellationToken);
        var series = await MarketSeries.LoadAsync(db, instrument.Id, basis, display, null, cancellationToken);
        var result = InvestmentSimulator.Simulate(series.Points, request.Initial, request.Monthly, request.Years);
        if (result is null)
        {
            return Result.Fail<SimulationDto>(ErrorKind.NotFound, "no-history");
        }

        return Result.Ok(new SimulationDto(basis.ToString(), request.Years, series.Currency, series.OriginalCurrency, result));
    }
}

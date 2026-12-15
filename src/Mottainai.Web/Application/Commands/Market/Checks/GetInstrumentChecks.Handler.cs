using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Application.Market.Checks;

namespace Mottainai.Web.Application.Commands.Market.Checks;

public sealed class GetInstrumentChecksHandler(IAppDbContext db, ICheckRecomputer recomputer, TradingCalendar calendar, ICheckSettings settings, TimeProvider clock)
    : IRequestHandler<GetInstrumentChecks, ValueTask<Result<InstrumentChecksDto>>>
{
    public async ValueTask<Result<InstrumentChecksDto>> Handle(GetInstrumentChecks request, CancellationToken cancellationToken)
    {
        var instrument = MarketKeys.IsValid(request.Key) ? await db.MarketInstruments.AsNoTracking().FirstOrDefaultAsync(i => i.Key == request.Key, cancellationToken) : null;
        if (instrument is null)
        {
            return Result.Fail<InstrumentChecksDto>(ErrorKind.NotFound, "instrument-not-found");
        }

        if (instrument.AssetClass != AssetClass.Stock)
        {
            return Result.Fail<InstrumentChecksDto>(ErrorKind.NotFound, "checks-not-available");
        }

        var rows = await ReadAsync(instrument.Id, cancellationToken);
        if (instrument.IsActive && (rows.Count == 0 || rows.Max(r => r.ComputedAt) < clock.GetUtcNow() - StaleAfter))
        {
            // A stock outside tonight's universe, or one the first run has not reached yet: computed from what is stored and kept. One the nights no longer reach (it left the universe) is computed again when
            // its rows are older than the nightly cadence, so its price and report ages do not stay as they were the first time.
            await recomputer.RecomputeAsync(instrument.Id, cancellationToken);
            rows = await ReadAsync(instrument.Id, cancellationToken);
        }

        var screen = await db.InstrumentScreens.AsNoTracking().FirstOrDefaultAsync(s => s.InstrumentId == instrument.Id, cancellationToken);
        var results = rows.Select(r => CheckDetail.Read(r.CheckKey, r.Level, r.Reason, r.Detail)).OrderBy(r => CheckKeys.All.ToList().IndexOf(r.Key)).ToList();
        var run = await db.CheckRuns.AsNoTracking().OrderByDescending(r => r.AsOf).ThenByDescending(r => r.Id).FirstOrDefaultAsync(cancellationToken);
        var reference = await db.CheckReferenceRates.AsNoTracking().OrderByDescending(r => r.SetAt).ThenByDescending(r => r.Id).FirstOrDefaultAsync(cancellationToken);
        var funnelAsOf = run?.FunnelRunId is { } funnel ? await db.FunnelRuns.AsNoTracking().Where(f => f.Id == funnel).Select(f => (DateTimeOffset?)f.AsOf).FirstOrDefaultAsync(cancellationToken) : null;
        var order = OrderTiming.Evaluate(calendar.Session(instrument.HomeMic), instrument.HomeMic, clock.GetUtcNow(), settings.Parameters);

        return Result.Ok(new InstrumentChecksDto(
            instrument.Key,
            instrument.Name,
            [.. results.Select(CheckMapper.Line)],
            CheckMapper.Summary(CheckSummary.Of(results)),
            [.. order.Select(CheckMapper.Line)],
            instrument.HomeMic,
            rows.Count == 0 ? null : rows.Max(r => r.ComputedAt),
            rows.Count == 0 ? run?.ParamsVersion : rows.Max(r => r.ParamsVersion),
            run?.FunnelRunId,
            funnelAsOf,
            reference is null ? null : new CheckReferenceDto(reference.Rate, reference.Label, reference.AsOf),
            screen is null ? null : CheckMapper.Screen(screen)));
    }

    private static readonly TimeSpan StaleAfter = TimeSpan.FromDays(2);

    private Task<List<MarketInstrumentCheck>> ReadAsync(Guid instrumentId, CancellationToken cancellationToken) =>
        db.InstrumentChecks.AsNoTracking().Where(c => c.InstrumentId == instrumentId).ToListAsync(cancellationToken);
}

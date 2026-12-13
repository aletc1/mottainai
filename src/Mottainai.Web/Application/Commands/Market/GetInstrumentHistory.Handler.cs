using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Market;

public sealed class GetInstrumentHistoryHandler(IAppDbContext db, IInstrumentDataLoader loader, ExchangeCalendar calendar, TimeProvider clock)
    : IRequestHandler<GetInstrumentHistory, ValueTask<Result<InstrumentHistoryDto>>>
{
    private static readonly string[] Ranges = ["1D", "1M", "6M", "1Y", "5Y", "MAX"];

    public async ValueTask<Result<InstrumentHistoryDto>> Handle(GetInstrumentHistory request, CancellationToken cancellationToken)
    {
        var range = Ranges.FirstOrDefault(r => string.Equals(r, request.Range, StringComparison.OrdinalIgnoreCase));
        if (range is null)
        {
            return Result.Fail<InstrumentHistoryDto>(ErrorKind.Invalid, "invalid-range");
        }

        if (!MarketSeries.TryParseBasis(request.Basis, out var basis))
        {
            return Result.Fail<InstrumentHistoryDto>(ErrorKind.Invalid, "invalid-basis");
        }

        if (!DisplayCurrencies.TryParse(request.Currency, out var display))
        {
            return Result.Fail<InstrumentHistoryDto>(ErrorKind.Invalid, "invalid-currency");
        }

        var instrument = MarketKeys.IsValid(request.Key) ? await db.MarketInstruments.AsNoTracking().FirstOrDefaultAsync(i => i.Key == request.Key, cancellationToken) : null;
        if (instrument is null || !AssetPageBlocks.HasPrice(instrument.AssetClass))
        {
            return Result.Fail<InstrumentHistoryDto>(ErrorKind.NotFound, "instrument-not-found");
        }

        var open = instrument.Venue is { } venue && calendar.Venues.Contains(venue) && calendar.IsOpen(venue, clock.GetUtcNow());

        return Result.Ok(range == "1D"
            ? await IntradayAsync(instrument, basis, display, open, cancellationToken)
            : await DailyAsync(instrument, range, basis, display, open, cancellationToken));
    }

    private async Task<InstrumentHistoryDto> DailyAsync(MarketInstrument instrument, string range, ReturnBasis basis, string? display, bool open, CancellationToken cancellationToken)
    {
        var failure = await loader.EnsureHistoryAsync(instrument.Id, cancellationToken);
        DateOnly? from = null;
        if (range != "MAX")
        {
            var last = await db.MarketDailyBars.AsNoTracking().Where(b => b.InstrumentId == instrument.Id).MaxAsync(b => (DateOnly?)b.BarDate, cancellationToken);
            from = last is { } end ? range switch { "1M" => end.AddMonths(-1), "6M" => end.AddMonths(-6), "1Y" => end.AddYears(-1), _ => end.AddYears(-5) } : null;
        }

        var series = await MarketSeries.LoadAsync(db, instrument.Id, basis, display, from, cancellationToken);
        var points = series.Points.Select(p => new HistoryPointDto(new DateTimeOffset(p.Date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), Math.Round(p.Value, 8))).ToList();

        return new InstrumentHistoryDto(range, basis.ToString(), series.Currency, series.OriginalCurrency, points, series.Source, series.FetchedAt, open, series.Notice ?? (points.Count == 0 && failure is not null ? $"history:{failure}" : null));
    }

    private async Task<InstrumentHistoryDto> IntradayAsync(MarketInstrument instrument, ReturnBasis basis, string? display, bool open, CancellationToken cancellationToken)
    {
        var data = await loader.GetIntradayAsync(instrument.Id, cancellationToken);
        if (data is null || data.Bars.Count == 0)
        {
            return new InstrumentHistoryDto("1D", basis.ToString(), instrument.Currency, instrument.Currency, [], null, null, open, "no-intraday");
        }

        var native = data.Currency ?? instrument.Currency;
        FxTable? fx = null;
        string? notice = null;
        var shown = native;
        if (display is not null && native is not null && !string.Equals(native, display, StringComparison.OrdinalIgnoreCase))
        {
            fx = new FxTable(await db.FxRates.AsNoTracking().Where(r => r.Currency == display || r.Currency == native).ToListAsync(cancellationToken));
            if (fx.Convert(1m, native, display, data.SessionDate) is null)
            {
                fx = null;
                notice = "fx-unavailable";
            }
            else
            {
                shown = display;
            }
        }

        var points = data.Bars.Select(b => new HistoryPointDto(b.Time, Math.Round(fx is null ? b.Close : fx.Convert(b.Close, native!, display!, data.SessionDate)!.Value, 8))).ToList();

        return new InstrumentHistoryDto("1D", basis.ToString(), shown, native, points, "yahoo", data.FetchedAt, open, notice);
    }
}

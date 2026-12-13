using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Market;

/// <summary>The stored daily closes of an instrument as a series, on a basis and in a currency (converted day by day).</summary>
internal static class MarketSeries
{
    public sealed record Loaded(IReadOnlyList<PricePoint> Points, string? OriginalCurrency, string? Currency, string? Source, DateTimeOffset? FetchedAt, string? Notice);

    public static bool TryParseBasis(string? value, out ReturnBasis basis)
    {
        basis = ReturnBasis.TotalReturn;

        return string.IsNullOrWhiteSpace(value) || Enum.TryParse(value, ignoreCase: true, out basis) && Enum.IsDefined(basis);
    }

    public static async Task<Loaded> LoadAsync(IAppDbContext db, Guid instrumentId, ReturnBasis basis, string? display, DateOnly? from, CancellationToken cancellationToken)
    {
        var bars = db.MarketDailyBars.AsNoTracking().Where(b => b.InstrumentId == instrumentId);
        if (from is { } start)
        {
            bars = bars.Where(b => b.BarDate >= start);
        }

        var rows = await bars.OrderBy(b => b.BarDate).Select(b => new { b.BarDate, b.Close, b.AdjClose, b.Currency, b.Source, b.FetchedAt }).ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return new Loaded([], null, null, null, null, "no-history");
        }

        var native = rows[^1].Currency;
        var points = rows.Select(r => new PricePoint(r.BarDate, basis == ReturnBasis.TotalReturn ? r.AdjClose : r.Close)).ToList();
        var source = rows[^1].Source;
        var fetched = rows.Max(r => r.FetchedAt);
        if (display is null || native is null || string.Equals(native, display, StringComparison.OrdinalIgnoreCase))
        {
            return new Loaded(points, native, native, source, fetched, null);
        }

        var fx = new FxTable(await db.FxRates.AsNoTracking().Where(r => r.Currency == display || r.Currency == native).ToListAsync(cancellationToken));
        var converted = new List<PricePoint>(points.Count);
        foreach (var point in points)
        {
            if (fx.Convert(point.Value, native, display, point.Date) is { } value)
            {
                converted.Add(point with { Value = value });
            }
        }

        // Without the rates the series stays in its own currency and says so, instead of showing a partial conversion.
        return converted.Count < points.Count / 2 ? new Loaded(points, native, native, source, fetched, "fx-unavailable") : new Loaded(converted, native, display, source, fetched, null);
    }
}

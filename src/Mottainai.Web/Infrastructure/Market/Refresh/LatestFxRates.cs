using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>The latest ECB rate stored per currency (units per euro), used to state a market cap in euros. A currency with no recent rate is simply absent: unknown, never guessed.</summary>
public static class LatestFxRates
{
    public static async Task<Func<string, decimal?>> LoadAsync(MottainaiDbContext db, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var since = DateOnly.FromDateTime(now.UtcDateTime).AddDays(-30);
        var rows = await db.FxRates.Where(r => r.RateDate >= since).Select(r => new { r.Currency, r.RateDate, r.EurRate }).ToListAsync(cancellationToken);
        var latest = rows.GroupBy(r => r.Currency, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.RateDate).First().EurRate, StringComparer.OrdinalIgnoreCase);

        return currency => latest.TryGetValue(currency, out var rate) ? rate : null;
    }
}

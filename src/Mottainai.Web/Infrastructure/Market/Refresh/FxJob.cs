using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Market.Refresh;

/// <summary>
/// The ECB reference rates: the whole history the first time (for the currencies of <c>Market:FxCurrencies</c>) and whenever a configured currency has no rate stored yet (one added to the
/// list later, which INV-4 needs for the currency of a company's accounts), the latest day otherwise. Idempotent: rates are upserted by day and currency. A configured currency the ECB does
/// not publish would bring the history back on every run, so the default list holds only published ones.
/// </summary>
public sealed class FxJob(IServiceScopeFactory scopes, IFxRateSource source, IOptions<MarketOptions> options) : IMarketRefreshJob
{
    public MarketRunKind Kind => MarketRunKind.Fx;

    public async Task<JobResult> RunAsync(MarketRefreshRun run, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var wanted = options.Value.FxCurrencies.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var stored = await db.FxRates.Select(r => r.Currency).Distinct().ToListAsync(cancellationToken);
        var complete = stored.Count > 0 && wanted.All(w => stored.Contains(w, StringComparer.OrdinalIgnoreCase));
        var days = complete ? await source.GetLatestAsync(cancellationToken) : await source.GetHistoryAsync(cancellationToken);
        var from = days.Min(d => d.Date);
        var existing = await db.FxRates.Where(r => r.RateDate >= from).ToDictionaryAsync(r => (r.RateDate, r.Currency), cancellationToken);
        var written = 0;
        foreach (var day in days)
        {
            foreach (var (currency, rate) in day.PerEur.Where(p => wanted.Contains(p.Key)))
            {
                if (!existing.TryGetValue((day.Date, currency), out var row))
                {
                    db.FxRates.Add(new FxRate { RateDate = day.Date, Currency = currency, EurRate = rate, Source = "ECB" });
                    written++;
                }
                else if (row.EurRate != rate)
                {
                    row.EurRate = rate;
                    written++;
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        return new JobResult(days.Count, written, 0, 0);
    }
}

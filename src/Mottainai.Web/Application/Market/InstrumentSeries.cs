using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Market;

/// <summary>
/// What changes when an instrument is priced on another line (another Yahoo symbol): the stored series belong to the old line and must not be mixed with the new one. Shared by the
/// administrator's symbol override and by the nightly move to the home line. Tracked EF only; the caller saves. The company's own data (fundamentals, classification, profile, description) stays.
/// </summary>
public static class InstrumentSeries
{
    public static async Task ResetAsync(IAppDbContext db, MarketInstrument instrument, string newSymbol, CancellationToken cancellationToken)
    {
        var id = instrument.Id;
        db.MarketDailyBars.RemoveRange(await db.MarketDailyBars.Where(b => b.InstrumentId == id).ToListAsync(cancellationToken));
        db.MarketDividends.RemoveRange(await db.MarketDividends.Where(d => d.InstrumentId == id).ToListAsync(cancellationToken));
        db.InstrumentRiskMetrics.RemoveRange(await db.InstrumentRiskMetrics.Where(r => r.InstrumentId == id).ToListAsync(cancellationToken));
        db.MarketQuotes.RemoveRange(await db.MarketQuotes.Where(q => q.InstrumentId == id).ToListAsync(cancellationToken));
        db.MarketIntradayCache.RemoveRange(await db.MarketIntradayCache.Where(c => c.InstrumentId == id).ToListAsync(cancellationToken));
        db.MarketDividendStats.RemoveRange(await db.MarketDividendStats.Where(s => s.InstrumentId == id).ToListAsync(cancellationToken));
        // The venue and the currency came from the old line: they are derived again from the new one (the loader fills them with ??=).
        instrument.Venue = YahooSymbolMapper.VenueOf(newSymbol);
        instrument.Currency = null;
    }
}

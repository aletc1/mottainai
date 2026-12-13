using System.Text.RegularExpressions;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed partial class SetInstrumentSymbolHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock, ILogger<SetInstrumentSymbolHandler> logger) : IRequestHandler<SetInstrumentSymbol, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(SetInstrumentSymbol request, CancellationToken cancellationToken)
    {
        var symbol = request.Symbol.Trim();
        if (!SymbolPattern().IsMatch(symbol))
        {
            return Result.Fail(ErrorKind.Invalid, "invalid-symbol");
        }

        var instrument = MarketKeys.IsValid(request.Key) ? await db.MarketInstruments.FirstOrDefaultAsync(i => i.Key == request.Key, cancellationToken) : null;
        if (instrument is null)
        {
            return Result.Fail(ErrorKind.NotFound, "instrument-not-found");
        }

        var row = await db.InstrumentSymbols.FirstOrDefaultAsync(s => s.InstrumentId == instrument.Id && s.Provider == MarketIssues.Provider, cancellationToken);
        if (row is null)
        {
            db.InstrumentSymbols.Add(new InstrumentSymbol { InstrumentId = instrument.Id, Provider = MarketIssues.Provider, Symbol = symbol, Origin = SymbolOrigin.Manual });
        }
        else if (!string.Equals(row.Symbol, symbol, StringComparison.Ordinal))
        {
            // Another symbol is another series: what was stored under the old one must not be mixed in.
            db.MarketDailyBars.RemoveRange(await db.MarketDailyBars.Where(b => b.InstrumentId == instrument.Id).ToListAsync(cancellationToken));
            db.MarketDividends.RemoveRange(await db.MarketDividends.Where(d => d.InstrumentId == instrument.Id).ToListAsync(cancellationToken));
            db.InstrumentRiskMetrics.RemoveRange(await db.InstrumentRiskMetrics.Where(r => r.InstrumentId == instrument.Id).ToListAsync(cancellationToken));
            db.MarketQuotes.RemoveRange(await db.MarketQuotes.Where(q => q.InstrumentId == instrument.Id).ToListAsync(cancellationToken));
            row.Symbol = symbol;
            row.Origin = SymbolOrigin.Manual;
            row.VerifiedAt = null;
            // The venue and the currency came from the old line: they are derived again from the new one (the loader fills them with ??=).
            instrument.Venue = YahooSymbolMapper.VenueOf(symbol);
            instrument.Currency = null;
        }
        else
        {
            row.Origin = SymbolOrigin.Manual;
        }

        instrument.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);
        logger.Override(current.UserId, "symbol", instrument.Id);

        return Result.Ok();
    }

    [GeneratedRegex(@"^[A-Za-z0-9.\-=^]{1,20}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex SymbolPattern();
}

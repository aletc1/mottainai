using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>What needs an administrator: an instrument whose class could not be told (<c>unclassified</c>), and a priced one with no provider symbol (<c>no-symbol</c>).</summary>
internal static class MarketIssues
{
    public const string Unclassified = "unclassified";
    public const string NoSymbol = "no-symbol";
    public const string Provider = "yahoo";

    public static IQueryable<MarketInstrument> UnclassifiedQuery(IAppDbContext db) => db.MarketInstruments.AsNoTracking().Where(i => i.IsActive && i.AssetClass == AssetClass.Other);

    public static IQueryable<MarketInstrument> NoSymbolQuery(IAppDbContext db) =>
        db.MarketInstruments.AsNoTracking().Where(i => i.IsActive
            && (i.AssetClass == AssetClass.Stock || i.AssetClass == AssetClass.Etp || i.AssetClass == AssetClass.Crypto || i.AssetClass == AssetClass.Index || i.AssetClass == AssetClass.Commodity)
            && !db.InstrumentSymbols.Any(s => s.InstrumentId == i.Id && s.Provider == Provider));
}

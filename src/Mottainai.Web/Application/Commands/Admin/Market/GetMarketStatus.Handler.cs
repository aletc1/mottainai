using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Commands.Market;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed class GetMarketStatusHandler(IAppDbContext db, IMarketSettings settings) : IRequestHandler<GetMarketStatus, ValueTask<MarketStatusDto>>
{
    public async ValueTask<MarketStatusDto> Handle(GetMarketStatus request, CancellationToken cancellationToken)
    {
        var sources = await db.MarketSourceHealth.AsNoTracking().OrderBy(s => s.Source)
            .Select(s => new MarketSourceStatusDto(s.Source, s.LastSuccessAt, s.LastFailureAt, s.LastErrorCode, s.ConsecutiveFailures)).ToListAsync(cancellationToken);
        var perClass = await db.MarketInstruments.AsNoTracking().Where(i => i.IsActive).GroupBy(i => i.AssetClass).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        var counts = Enum.GetValues<AssetClass>().ToDictionary(c => InstrumentMapper.ClassName(c), c => perClass.Where(p => p.Key == c).Sum(p => p.Count), StringComparer.Ordinal);
        var issues = await MarketIssues.UnclassifiedQuery(db).CountAsync(cancellationToken) + await MarketIssues.NoSymbolQuery(db).CountAsync(cancellationToken);

        return new MarketStatusDto(sources, counts, settings.AllowPersonalUseSources, issues);
    }
}

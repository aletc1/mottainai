using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Commands.Market;

namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed class ListMarketIssuesHandler(IAppDbContext db) : IRequestHandler<ListMarketIssues, ValueTask<IReadOnlyList<MarketIssueDto>>>
{
    public async ValueTask<IReadOnlyList<MarketIssueDto>> Handle(ListMarketIssues request, CancellationToken cancellationToken)
    {
        var issues = new List<MarketIssueDto>();
        foreach (var (reason, query) in new[] { (MarketIssues.Unclassified, MarketIssues.UnclassifiedQuery(db)), (MarketIssues.NoSymbol, MarketIssues.NoSymbolQuery(db)) })
        {
            var rows = await query.OrderBy(i => i.Name).Take(ListMarketIssues.PerReason)
                .Select(i => new { i.Id, i.Key, i.Isin, i.Name, i.AssetClass }).ToListAsync(cancellationToken);
            var ids = rows.Select(r => r.Id).ToList();
            var raw = await db.BrokerCatalog.AsNoTracking().Where(c => ids.Contains(c.InstrumentId)).Select(c => new { c.InstrumentId, c.RawType }).ToListAsync(cancellationToken);
            issues.AddRange(rows.Select(r => new MarketIssueDto(r.Key, r.Isin, r.Name, InstrumentMapper.ClassName(r.AssetClass), reason, raw.FirstOrDefault(c => c.InstrumentId == r.Id)?.RawType)));
        }

        return issues;
    }
}

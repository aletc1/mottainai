using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;

namespace Mottainai.Web.Application.Commands.Admin.Market;

public sealed class ListMarketRunsHandler(IAppDbContext db) : IRequestHandler<ListMarketRuns, ValueTask<IReadOnlyList<MarketRunDto>>>
{
    public async ValueTask<IReadOnlyList<MarketRunDto>> Handle(ListMarketRuns request, CancellationToken cancellationToken)
    {
        var rows = await db.MarketRefreshRuns.AsNoTracking().OrderByDescending(r => r.CreatedAt).Take(ListMarketRuns.Count).ToListAsync(cancellationToken);

        return rows.Select(r => new MarketRunDto(r.Id, r.Kind.ToString(), r.Scope, r.WindowAt, r.Trigger.ToString(), r.Status.ToString(), r.CreatedAt, r.StartedAt, r.FinishedAt, r.Attempt, r.Total, r.Ok, r.Failed, r.Skipped, r.ErrorCode)).ToList();
    }
}

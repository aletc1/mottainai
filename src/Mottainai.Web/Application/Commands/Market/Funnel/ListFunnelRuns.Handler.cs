using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;

namespace Mottainai.Web.Application.Commands.Market.Funnel;

public sealed class ListFunnelRunsHandler(IAppDbContext db) : IRequestHandler<ListFunnelRuns, ValueTask<IReadOnlyList<FunnelRunDto>>>
{
    public async ValueTask<IReadOnlyList<FunnelRunDto>> Handle(ListFunnelRuns request, CancellationToken cancellationToken)
    {
        var rows = await db.FunnelRuns.AsNoTracking().OrderByDescending(r => r.AsOf).ThenByDescending(r => r.Id).Take(ListFunnelRuns.Count).ToListAsync(cancellationToken);

        return [.. rows.Select(r => new FunnelRunDto(r.Id, r.AsOf, r.ParamsVersion, r.Evaluated, r.Scored))];
    }
}

using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Application.Commands.Market.Funnel;

public sealed class ListFunnelRunsHandler(IAppDbContext db) : IRequestHandler<ListFunnelRuns, ValueTask<FunnelRunsDto>>
{
    public async ValueTask<FunnelRunsDto> Handle(ListFunnelRuns request, CancellationToken cancellationToken)
    {
        var rows = await db.FunnelRuns.AsNoTracking().OrderByDescending(r => r.AsOf).ThenByDescending(r => r.Id).Take(ListFunnelRuns.Count).ToListAsync(cancellationToken);

        // Only a status and a time: a run that failed publishes nothing, so this is the one place that tells "failed" from "never ran" (the reason stays with the administrator).
        var attempt = await db.MarketRefreshRuns.AsNoTracking().Where(r => r.Kind == MarketRunKind.Funnel)
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Select(r => new { r.Status, r.CreatedAt, r.StartedAt, r.FinishedAt }).FirstOrDefaultAsync(cancellationToken);
        var indexKeys = await db.IndexMemberships.AsNoTracking().Select(m => m.IndexKey).Distinct().OrderBy(k => k).ToListAsync(cancellationToken);

        return new FunnelRunsDto(
            [.. rows.Select(r => new FunnelRunDto(r.Id, r.AsOf, r.ParamsVersion, r.Evaluated, r.Scored))],
            attempt is null ? null : new FunnelAttemptDto(attempt.Status.ToString(), attempt.FinishedAt ?? attempt.StartedAt ?? attempt.CreatedAt),
            indexKeys);
    }
}

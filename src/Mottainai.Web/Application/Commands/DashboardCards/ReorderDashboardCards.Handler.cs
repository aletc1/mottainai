using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.DashboardCards;

public sealed class ReorderDashboardCardsHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock) : IRequestHandler<ReorderDashboardCards, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(ReorderDashboardCards request, CancellationToken cancellationToken)
    {
        var cards = await db.DashboardCards.OrderBy(c => c.Position).ThenBy(c => c.CreatedAt).ToListAsync(cancellationToken);
        var named = request.Order.Distinct().ToList();
        if (named.Any(id => cards.All(c => c.Id != id)))
        {
            return Result.Fail(ErrorKind.NotFound, "card-not-found");
        }

        var ordered = named.Select(id => cards.First(c => c.Id == id)).Concat(cards.Where(c => !named.Contains(c.Id))).ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].Position = i;
        }

        db.AuditLog.Add(AuditEntries.Create(current.UserId, "dashboard.card.reordered", clock.GetUtcNow(), nameof(DashboardCard), null, new { origin = request.Origin.ToString(), cards = ordered.Count }));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok();
    }
}

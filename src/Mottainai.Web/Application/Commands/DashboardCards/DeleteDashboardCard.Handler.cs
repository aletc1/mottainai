using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.DashboardCards;

public sealed class DeleteDashboardCardHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock) : IRequestHandler<DeleteDashboardCard, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(DeleteDashboardCard request, CancellationToken cancellationToken)
    {
        var card = await db.DashboardCards.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (card is null)
        {
            return Result.Fail(ErrorKind.NotFound, "card-not-found");
        }

        // Nothing cascades in this database: the rows go first, in the same save.
        var rows = await db.DashboardCardRows.Where(r => r.CardId == card.Id).ToListAsync(cancellationToken);
        db.DashboardCardRows.RemoveRange(rows);
        db.DashboardCards.Remove(card);
        db.AuditLog.Add(AuditEntries.Create(current.UserId, "dashboard.card.deleted", clock.GetUtcNow(), nameof(DashboardCard), card.Id.ToString(), new { origin = request.Origin.ToString(), rows = rows.Count }));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok();
    }
}

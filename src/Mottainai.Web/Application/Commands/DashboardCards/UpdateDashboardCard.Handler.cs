using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.DashboardCards;

public sealed class UpdateDashboardCardHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock) : IRequestHandler<UpdateDashboardCard, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(UpdateDashboardCard request, CancellationToken cancellationToken)
    {
        var card = await db.DashboardCards.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);
        if (card is null)
        {
            return Result.Fail(ErrorKind.NotFound, "card-not-found");
        }

        if (request.Title is null && request.Rows is null && request.ShowAllTime is null)
        {
            // Nothing to change is a mistake of the caller, not an update (and not an audit row).
            return Result.Fail(ErrorKind.Invalid, "invalid-card");
        }

        var title = request.Title is null ? card.Title : DashboardCardRules.CleanTitle(request.Title);
        var existing = await db.DashboardCardRows.Where(r => r.CardId == card.Id).OrderBy(r => r.Position).ToListAsync(cancellationToken);
        var rows = request.Rows ?? [.. existing.Select(r => new DashboardCardRowInput(r.Label, r.CategoryId, r.TagId, DashboardCardRules.SignName(r.Sign)))];
        if (DashboardCardRules.Validate(title, rows) is { } invalid)
        {
            return Result.Fail(ErrorKind.Invalid, invalid);
        }

        if (request.Rows is not null)
        {
            if (!await DashboardCardRules.NodesExistAsync(db, rows, cancellationToken))
            {
                return Result.Fail(ErrorKind.NotFound, "node-not-found");
            }

            db.DashboardCardRows.RemoveRange(existing);
            db.DashboardCardRows.AddRange(CreateDashboardCardHandler.NewRows(card.Id, rows));
        }

        card.Title = title;
        card.ShowAllTime = request.ShowAllTime ?? card.ShowAllTime;
        db.AuditLog.Add(AuditEntries.Create(current.UserId, "dashboard.card.updated", clock.GetUtcNow(), nameof(Domain.Entities.DashboardCard), card.Id.ToString(), new { origin = request.Origin.ToString(), rows = rows.Count, replacedRows = request.Rows is not null, showAllTime = card.ShowAllTime }));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok();
    }
}

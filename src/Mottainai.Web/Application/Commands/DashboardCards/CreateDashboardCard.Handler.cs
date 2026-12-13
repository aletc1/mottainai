using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.DashboardCards;

public sealed class CreateDashboardCardHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock) : IRequestHandler<CreateDashboardCard, ValueTask<Result<CreatedCardDto>>>
{
    public async ValueTask<Result<CreatedCardDto>> Handle(CreateDashboardCard request, CancellationToken cancellationToken)
    {
        var title = DashboardCardRules.CleanTitle(request.Title);
        if (DashboardCardRules.Validate(title, request.Rows) is { } invalid)
        {
            return Result.Fail<CreatedCardDto>(ErrorKind.Invalid, invalid);
        }

        if (!await DashboardCardRules.NodesExistAsync(db, request.Rows, cancellationToken))
        {
            return Result.Fail<CreatedCardDto>(ErrorKind.NotFound, "node-not-found");
        }

        if (await db.DashboardCards.CountAsync(cancellationToken) >= DashboardCardRules.MaxCards)
        {
            return Result.Fail<CreatedCardDto>(ErrorKind.Conflict, "card-limit");
        }

        var last = await db.DashboardCards.MaxAsync(c => (int?)c.Position, cancellationToken) ?? -1;
        var card = new DashboardCard { Title = title, Position = last + 1, ShowAllTime = request.ShowAllTime };
        db.DashboardCards.Add(card);
        db.DashboardCardRows.AddRange(NewRows(card.Id, request.Rows));
        db.AuditLog.Add(AuditEntries.Create(current.UserId, "dashboard.card.created", clock.GetUtcNow(), nameof(DashboardCard), card.Id.ToString(), new { origin = request.Origin.ToString(), rows = request.Rows.Count }));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok(new CreatedCardDto(card.Id));
    }

    public static List<DashboardCardRow> NewRows(Guid cardId, IReadOnlyList<DashboardCardRowInput> rows) =>
        [.. rows.Select((row, index) =>
        {
            // The signs were validated by the caller; a bad one would have been refused before this point.
            var sign = DashboardCardRules.TryParseSign(row.Sign, out var parsed) ? parsed : Domain.Enums.CardRowSign.Net;
            return new DashboardCardRow { CardId = cardId, Position = index, Label = row.Label.Trim(), CategoryId = row.CategoryId, TagId = row.TagId, Sign = sign };
        })];
}

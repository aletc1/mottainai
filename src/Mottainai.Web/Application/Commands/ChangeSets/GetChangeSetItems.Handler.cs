using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.ChangeSets;

public sealed class GetChangeSetItemsHandler(IAppDbContext db, ClassificationLoader loader) : IRequestHandler<GetChangeSetItems, ValueTask<Result<ChangeSetItemPageDto>>>
{
    public const int MaxPageSize = 200;

    public async ValueTask<Result<ChangeSetItemPageDto>> Handle(GetChangeSetItems request, CancellationToken cancellationToken)
    {
        ItemOutcome? outcome = null;
        if (!string.IsNullOrWhiteSpace(request.Outcome))
        {
            if (!Enum.TryParse<ItemOutcome>(request.Outcome, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
            {
                return Result.Fail<ChangeSetItemPageDto>(ErrorKind.Invalid, "invalid-outcome");
            }

            outcome = parsed;
        }

        if (!await db.ChangeSets.AnyAsync(c => c.Id == request.Id, cancellationToken))
        {
            return Result.Fail<ChangeSetItemPageDto>(ErrorKind.NotFound, "change-set-not-found");
        }

        var page = Math.Clamp(request.Page, 1, 1_000_000);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);
        var query = db.ChangeSetItems.AsNoTracking().Where(i => i.ChangeSetId == request.Id);
        if (outcome is { } wanted)
        {
            query = query.Where(i => i.Outcome == wanted);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(i => i.TransactionId).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var ids = items.Select(i => i.TransactionId).ToList();
        var rows = (await db.Transactions.AsNoTracking().Where(t => ids.Contains(t.Id)).Select(t => new { t.Id, t.BookingDate, Amount = t.Amount.Amount, Currency = t.Amount.Currency, t.Description, t.CounterpartyName }).ToListAsync(cancellationToken)).ToDictionary(t => t.Id);
        var categories = new TreeIndex(await db.Categories.AsNoTracking().ToListAsync(cancellationToken));
        _ = loader;

        string? Name(Guid? id) => id is { } category ? categories.DisplayPath(category) : null;

        var dtos = items.Select(item =>
        {
            var (before, after) = (StateSnapshots.Deserialize(item.Before), StateSnapshots.Deserialize(item.After));
            var row = rows[item.TransactionId];
            var beforeTags = before.Tags.Select(t => t.TagId).ToHashSet();
            var afterTags = after.Tags.Select(t => t.TagId).ToHashSet();

            return new ChangeSetItemDto(
                item.TransactionId, row.BookingDate, row.Amount, row.Currency.Code, row.Description, row.CounterpartyName,
                before.CategoryId, Name(before.CategoryId), after.CategoryId, Name(after.CategoryId),
                before.MovementType.ToString(), after.MovementType.ToString(),
                [.. afterTags.Except(beforeTags)], [.. beforeTags.Except(afterTags)], item.Outcome.ToString());
        }).ToList();

        return Result.Ok(new ChangeSetItemPageDto(dtos, total, page, pageSize));
    }
}

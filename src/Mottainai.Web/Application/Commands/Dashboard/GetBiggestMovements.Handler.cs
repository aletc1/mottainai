using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Dashboard;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Dashboard;

public sealed class GetBiggestMovementsHandler(IAppDbContext db, TenantToday tenantToday) : IRequestHandler<GetBiggestMovements, ValueTask<Result<BiggestMovementsDto>>>
{
    public const int Count = 10;

    public async ValueTask<Result<BiggestMovementsDto>> Handle(GetBiggestMovements request, CancellationToken cancellationToken)
    {
        var scope = request.Scope;
        var today = await tenantToday.GetAsync(cancellationToken);
        if (DashboardPeriods.Resolve(scope, today) is not var (from, to))
        {
            return Result.Fail<BiggestMovementsDto>(ErrorKind.Invalid, "invalid-filter");
        }

        var tree = new CashflowTree(await TreeStore.LoadAsync(db, TreeKind.Category, cancellationToken));
        var tags = await TreeStore.LoadAsync(db, TreeKind.Tag, cancellationToken);
        var rows = CashflowQueries.Rows(db, TransactionStatus.Booked, from, to, scope);
        var currencies = (await rows.Select(r => r.Currency).Distinct().ToListAsync(cancellationToken)).OrderBy(c => c.Code, StringComparer.Ordinal).ToList();

        var result = new List<CurrencyBiggestMovementsDto>();
        foreach (var currency in currencies)
        {
            var top = await rows.Where(r => r.Currency == currency).OrderByDescending(r => Math.Abs(r.Amount)).ThenBy(r => r.Id).Take(Count).ToListAsync(cancellationToken);
            var ids = top.Select(r => r.Id).ToList();
            var texts = (await db.Transactions.Where(t => ids.Contains(t.Id)).Select(t => new { t.Id, t.CounterpartyName, t.Description }).ToListAsync(cancellationToken)).ToDictionary(t => t.Id);
            var tagsOf = (await db.TransactionTags.Where(tt => ids.Contains(tt.TransactionId)).Select(tt => new { tt.TransactionId, tt.TagId }).ToListAsync(cancellationToken)).ToLookup(tt => tt.TransactionId, tt => tt.TagId);

            result.Add(new CurrencyBiggestMovementsDto(currency.Code, [.. top.Select(row =>
            {
                var category = row.CategoryId is { } id ? tree.Tree.Find(id) as Category : null;
                var entry = tree.Of(row.CategoryId);
                var text = texts.GetValueOrDefault(row.Id);

                return new BiggestMovementDto(
                    row.Id,
                    row.BookingDate,
                    DashboardDtos.Round(row.Amount),
                    text?.CounterpartyName,
                    text?.Description,
                    entry.Bucket == CashflowBucket.Uncategorised ? null : row.CategoryId,
                    entry.Bucket == CashflowBucket.Uncategorised ? null : category?.Name,
                    entry.Bucket == CashflowBucket.Uncategorised ? "Uncategorised" : category?.Kind.ToString() ?? "Uncategorised",
                    [.. tagsOf[row.Id].Select(tagId => tags.Find(tagId)?.Name).Where(name => name is not null).Select(name => name!).Order(StringComparer.CurrentCultureIgnoreCase)]);
            })]));
        }

        return Result.Ok(new BiggestMovementsDto(from, to, result));
    }
}

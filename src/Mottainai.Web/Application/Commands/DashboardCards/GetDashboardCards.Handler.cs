using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Commands.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Dashboard;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.DashboardCards;

/// <summary>
/// Each row is a filter over <see cref="TotalsQuery"/>, so the holder's share, the joint view and the exclusion of internal transfers are the ones every total uses. Internal transfers only count in a row whose category
/// is in a transfer tree (the same rule as a node's own total). A row whose category or tag was archived still totals: archiving hides a node from pickers, it does not rewrite history. A card that shows the all-time
/// column also gets each row over the whole history, through the same filter with no dates (the holder and the joint view still apply).
/// </summary>
public sealed class GetDashboardCardsHandler(IAppDbContext db, TenantToday tenantToday) : IRequestHandler<GetDashboardCards, ValueTask<Result<DashboardCardsDto>>>
{
    public async ValueTask<Result<DashboardCardsDto>> Handle(GetDashboardCards request, CancellationToken cancellationToken)
    {
        var scope = request.Scope;
        var today = await tenantToday.GetAsync(cancellationToken);
        if (DashboardPeriods.Resolve(scope, today) is not var (from, to))
        {
            return Result.Fail<DashboardCardsDto>(ErrorKind.Invalid, "invalid-filter");
        }

        var cards = await db.DashboardCards.OrderBy(c => c.Position).ThenBy(c => c.CreatedAt).ToListAsync(cancellationToken);
        if (cards.Count == 0)
        {
            return Result.Ok(new DashboardCardsDto(from, to, []));
        }

        var rows = (await db.DashboardCardRows.OrderBy(r => r.Position).ToListAsync(cancellationToken)).ToLookup(r => r.CardId);
        var categories = await TreeStore.LoadAsync(db, TreeKind.Category, cancellationToken);
        var tags = await TreeStore.LoadAsync(db, TreeKind.Tag, cancellationToken);
        var plain = TotalsQuery.Rows(db, TransactionStatus.Booked, from, to, accountId: null, scope.HolderUserId, keepTransfers: false, scope.JointOnly);
        var withTransfers = TotalsQuery.Rows(db, TransactionStatus.Booked, from, to, accountId: null, scope.HolderUserId, keepTransfers: true, scope.JointOnly);
        var allPlain = TotalsQuery.Rows(db, TransactionStatus.Booked, from: null, to: null, accountId: null, scope.HolderUserId, keepTransfers: false, scope.JointOnly);
        var allWithTransfers = TotalsQuery.Rows(db, TransactionStatus.Booked, from: null, to: null, accountId: null, scope.HolderUserId, keepTransfers: true, scope.JointOnly);

        IQueryable<AmountRow> RowQuery(DashboardCardRow row, bool allTime = false)
        {
            var keep = row.CategoryId is { } id && categories.Find(id) is Category { Kind: CategoryKind.Transfer };
            var query = keep ? (allTime ? allWithTransfers : withTransfers) : (allTime ? allPlain : plain);
            if (row.CategoryId is { } categoryId)
            {
                var ids = categories.SubtreeIds(categoryId);
                query = query.Where(r => r.CategoryId != null && ids.Contains(r.CategoryId.Value));
            }

            if (row.TagId is { } tagId)
            {
                query = TotalsQuery.Tagged(db, query, tags.SubtreeIds(tagId));
            }

            return row.Sign switch
            {
                CardRowSign.Debit => query.Where(r => r.Amount < 0),
                CardRowSign.Credit => query.Where(r => r.Amount > 0),
                _ => query,
            };
        }

        async Task<List<AmountTotalDto>> TotalsAsync(IQueryable<AmountRow> query)
        {
            var totals = await query.GroupBy(r => r.Currency).Select(g => new { Currency = g.Key, Total = g.Sum(r => r.Amount), Count = g.Count() }).ToListAsync(cancellationToken);

            return [.. totals.OrderBy(x => x.Currency.Code, StringComparer.Ordinal).Select(x => new AmountTotalDto(x.Currency.Code, decimal.Round(x.Total, 2), x.Count))];
        }

        static List<AmountTotalDto> SumOf(IEnumerable<AmountTotalDto> totals) =>
            [.. totals.GroupBy(x => x.Currency).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => new AmountTotalDto(g.Key, g.Sum(x => x.Total), g.Sum(x => x.Count)))];

        var result = new List<DashboardCardDto>();
        foreach (var card in cards)
        {
            var cardRows = rows[card.Id].ToList();
            var dtos = new List<CardRowDto>();
            IQueryable<Guid>? union = null;
            IQueryable<Guid>? allTimeUnion = null;
            foreach (var row in cardRows)
            {
                var query = RowQuery(row);
                var totals = await TotalsAsync(query);
                var allTimeQuery = RowQuery(row, allTime: true);
                var allTime = card.ShowAllTime ? await TotalsAsync(allTimeQuery) : [];
                dtos.Add(new CardRowDto(
                    row.Id,
                    row.Label,
                    row.CategoryId,
                    row.CategoryId is { } c ? categories.DisplayPath(c) : null,
                    row.TagId,
                    row.TagId is { } t ? tags.DisplayPath(t) : null,
                    DashboardCardRules.SignName(row.Sign),
                    totals,
                    allTime));

                if (cardRows.Count > 1)
                {
                    var ids = query.Select(r => r.Id);
                    union = union is null ? ids : union.Union(ids);
                    if (card.ShowAllTime)
                    {
                        var allIds = allTimeQuery.Select(r => r.Id);
                        allTimeUnion = allTimeUnion is null ? allIds : allTimeUnion.Union(allIds);
                    }
                }
            }

            // A movement has one currency, so the movements the rows count more than once are all the rows' counts less the distinct movements.
            var distinct = union is null ? 0 : await union.CountAsync(cancellationToken);
            var cardTotals = SumOf(dtos.SelectMany(r => r.Totals));
            var overlap = cardRows.Count > 1 ? Math.Max(0, cardTotals.Sum(t => t.Count) - distinct) : 0;
            var allTimeTotals = SumOf(dtos.SelectMany(r => r.AllTimeTotals));
            var allTimeDistinct = allTimeUnion is null ? 0 : await allTimeUnion.CountAsync(cancellationToken);
            var allTimeOverlap = allTimeUnion is null ? 0 : Math.Max(0, allTimeTotals.Sum(t => t.Count) - allTimeDistinct);

            result.Add(new DashboardCardDto(card.Id, card.Title, card.Position, card.ShowAllTime, dtos, cardTotals, overlap, allTimeTotals, allTimeOverlap));
        }

        return Result.Ok(new DashboardCardsDto(from, to, result));
    }
}

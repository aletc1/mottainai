using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Dashboard;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Application.Tenancy;

namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>
/// One grouped query by category and currency, rolled up the tree in memory: every node's total is the sum of its subtree, so the parts add up to the parent. Internal transfers (by type or by category)
/// are left out; the uncategorised movements and the family's "uncategorised" node are one node. Only nodes with movements are listed.
/// </summary>
public sealed class GetCategoryBreakdownHandler(IAppDbContext db, TenantToday tenantToday) : IRequestHandler<GetCategoryBreakdown, ValueTask<Result<CategoryBreakdownDto>>>
{
    private sealed class Sums
    {
        public decimal Net { get; set; }

        public decimal OwnNet { get; set; }

        public decimal Credits { get; set; }

        public decimal Debits { get; set; }

        public int Count { get; set; }

        public int OwnCount { get; set; }
    }

    public async ValueTask<Result<CategoryBreakdownDto>> Handle(GetCategoryBreakdown request, CancellationToken cancellationToken)
    {
        var scope = request.Scope;
        var today = await tenantToday.GetAsync(cancellationToken);
        if (DashboardPeriods.Resolve(scope, today) is not var (from, to))
        {
            return Result.Fail<CategoryBreakdownDto>(ErrorKind.Invalid, "invalid-filter");
        }

        var tree = new CashflowTree(await TreeStore.LoadAsync(db, TreeKind.Category, cancellationToken));
        var groups = await CashflowQueries.ByCategoryAsync(CashflowQueries.Rows(db, TransactionStatus.Booked, from, to, scope), cancellationToken);
        var pending = await CashflowQueries.PendingAsync(db, from, to, scope, cancellationToken);

        var currencies = groups.Select(g => g.Currency).Concat(pending.Keys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        var result = new List<CurrencyBreakdownDto>();
        foreach (var currency in currencies)
        {
            var mine = groups.Where(g => g.Currency == currency).ToList();
            var totals = new Cashflow();
            var nature = new NatureSpending();
            var sums = new Dictionary<Guid, Sums>();
            var uncategorised = new Sums();
            var hasUncategorised = false;
            foreach (var group in mine)
            {
                totals.Add(tree, group);
                nature.Add(tree, group);
                var entry = tree.Of(group.CategoryId);
                var net = group.Credits + group.Debits;
                if (request.Nature is { } only && !only.Matches(entry))
                {
                    continue;
                }

                switch (entry.Bucket)
                {
                    case CashflowBucket.Excluded:
                        break;
                    case CashflowBucket.Uncategorised:
                        hasUncategorised = true;
                        uncategorised.Net += net;
                        uncategorised.OwnNet += net;
                        uncategorised.Credits += group.Credits;
                        uncategorised.Debits += group.Debits;
                        uncategorised.Count += group.Count;
                        uncategorised.OwnCount += group.Count;
                        break;
                    default:
                        RollUp(tree, group.CategoryId!.Value, net, group.Count, sums);
                        break;
                }
            }

            var nodes = new List<BreakdownNodeDto>();
            foreach (var (id, sum) in sums)
            {
                if (tree.Tree.Find(id) is not Category category)
                {
                    continue;
                }

                nodes.Add(new BreakdownNodeDto(
                    id,
                    category.ParentId,
                    category.Name,
                    category.Color,
                    category.Kind.ToString(),
                    tree.Tree.EffectiveNature(id)?.ToString(),
                    DashboardDtos.Round(sum.Net),
                    DashboardDtos.Round(sum.OwnNet),
                    sum.Count,
                    sum.OwnCount,
                    0m,
                    0m));
            }

            if (hasUncategorised)
            {
                var node = tree.UncategorisedRootId is { } id ? tree.Tree.Find(id) as Category : null;
                nodes.Add(new BreakdownNodeDto(
                    node?.Id,
                    null,
                    node?.Name ?? "",
                    node?.Color,
                    "Uncategorised",
                    null,
                    DashboardDtos.Round(uncategorised.Net),
                    DashboardDtos.Round(uncategorised.OwnNet),
                    uncategorised.Count,
                    uncategorised.OwnCount,
                    DashboardDtos.Round(uncategorised.Credits),
                    DashboardDtos.Round(uncategorised.Debits)));
            }

            result.Add(new CurrencyBreakdownDto(
                currency,
                totals.ToDto(),
                nature.ToDto(),
                pending.TryGetValue(currency, out var p) ? new PendingDto(p.Count, DashboardDtos.Round(p.Net)) : new PendingDto(0, 0m),
                nodes));
        }

        return Result.Ok(new CategoryBreakdownDto(from, to, result));
    }

    /// <summary>Adds a category's movements to itself (as its own) and to every ancestor.</summary>
    private static void RollUp(CashflowTree tree, Guid categoryId, decimal net, int count, Dictionary<Guid, Sums> sums)
    {
        for (var node = tree.Tree.Find(categoryId); node is not null; node = node.ParentId is { } parent ? tree.Tree.Find(parent) : null)
        {
            if (!sums.TryGetValue(node.Id, out var sum))
            {
                sum = new Sums();
                sums[node.Id] = sum;
            }

            sum.Net += net;
            sum.Count += count;
            if (node.Id == categoryId)
            {
                sum.OwnNet += net;
                sum.OwnCount += count;
            }
        }
    }
}

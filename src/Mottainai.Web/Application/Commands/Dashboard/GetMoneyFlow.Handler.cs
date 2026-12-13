using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Dashboard;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Categories;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Dashboard;

/// <summary>
/// The grouped query of the home page, read as steps. Income and spending are <see cref="Cashflow"/>, so they are the home page's figures; every other category is a line named after its node, never after a string in
/// this file. Savings lines are the children of the saving roots, transfer lines are the roots of the transfer trees (loans, loans granted, transfers to the children…). What moves between the family's own accounts is one
/// line: it is about nil when both sides are connected, and what is left is money that went to an account that is not.
/// </summary>
public sealed class GetMoneyFlowHandler(IAppDbContext db, TenantToday tenantToday) : IRequestHandler<GetMoneyFlow, ValueTask<Result<MoneyFlowDto>>>
{
    private sealed class Sum
    {
        public decimal Net { get; set; }

        public int Count { get; set; }

        public void Add(decimal net, int count)
        {
            Net += net;
            Count += count;
        }
    }

    public async ValueTask<Result<MoneyFlowDto>> Handle(GetMoneyFlow request, CancellationToken cancellationToken)
    {
        var scope = request.Scope;
        var today = await tenantToday.GetAsync(cancellationToken);
        if (DashboardPeriods.Resolve(scope, today) is not var (from, to))
        {
            return Result.Fail<MoneyFlowDto>(ErrorKind.Invalid, "invalid-filter");
        }

        var tree = new CashflowTree(await TreeStore.LoadAsync(db, TreeKind.Category, cancellationToken));
        var groups = await CashflowQueries.ByCategoryAsync(CashflowQueries.Rows(db, TransactionStatus.Booked, from, to, scope), cancellationToken);
        var own = await CashflowQueries.InternalTransfersAsync(db, from, to, scope, cancellationToken);
        var pending = await CashflowQueries.PendingAsync(db, from, to, scope, cancellationToken);

        var internalRoot = tree.Tree.Nodes.OfType<Category>().FirstOrDefault(c => c.Key == ProtectedCategories.InternalTransfer)?.Id;
        var transferRoots = tree.Tree.Nodes.OfType<Category>().Where(c => c.ParentId is null && c.Kind == CategoryKind.Transfer && c.Id != internalRoot).ToList();

        var currencies = groups.Select(g => g.Currency).Concat(own.Keys).Concat(pending.Keys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        var result = new List<CurrencyMoneyFlowDto>();
        foreach (var currency in currencies)
        {
            var flow = new Cashflow();
            var saving = new Dictionary<Guid, Sum>();
            var transfers = new Dictionary<Guid, Sum>();
            var ownAccounts = new Sum();
            foreach (var group in groups.Where(g => g.Currency == currency))
            {
                flow.Add(tree, group);
                var entry = tree.Of(group.CategoryId);
                var net = group.Credits + group.Debits;
                switch (entry.Bucket)
                {
                    case CashflowBucket.Saving:
                        Of(saving, SavingLine(tree, group.CategoryId!.Value)).Add(net, group.Count);
                        break;
                    case CashflowBucket.Excluded when entry.RootId == internalRoot:
                        ownAccounts.Add(net, group.Count);
                        break;
                    case CashflowBucket.Excluded when entry.RootId is { } root:
                        Of(transfers, root).Add(net, group.Count);
                        break;
                }
            }

            if (own.TryGetValue(currency, out var typed))
            {
                ownAccounts.Add(typed.Net, typed.Count);
            }

            var lines = new List<MoneyFlowLineDto>
            {
                new("Income", null, null, DashboardDtos.Round(flow.Income), 0),
                new("Spending", null, null, DashboardDtos.Round(-flow.Spending), 0),
                new("Net", null, null, DashboardDtos.Round(flow.Net), 0),
            };

            // Only the savings and investments that moved; every transfer tree that exists, even at nothing, so a loan nobody has drawn yet is still a line.
            foreach (var (id, sum) in saving.OrderBy(kv => Order(tree, kv.Key)))
            {
                lines.Add(new MoneyFlowLineDto("Saving", id, tree.Tree.Find(id)?.Name, DashboardDtos.Round(sum.Net), sum.Count));
            }

            foreach (var root in transferRoots.OrderBy(r => r.SortOrder).ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                var sum = transfers.GetValueOrDefault(root.Id);
                if (sum is null && !root.IsActive)
                {
                    continue;
                }

                lines.Add(new MoneyFlowLineDto("Transfer", root.Id, root.Name, DashboardDtos.Round(sum?.Net ?? 0m), sum?.Count ?? 0));
            }

            lines.Add(new MoneyFlowLineDto("OwnAccounts", null, null, DashboardDtos.Round(ownAccounts.Net), ownAccounts.Count));
            lines.Add(new MoneyFlowLineDto("Change", null, null, DashboardDtos.Round(lines.Where(l => l.Kind != "Income" && l.Kind != "Spending").Sum(l => l.Amount)), 0));

            result.Add(new CurrencyMoneyFlowDto(currency, lines, pending.TryGetValue(currency, out var p) ? new PendingDto(p.Count, DashboardDtos.Round(p.Net)) : new PendingDto(0, 0m)));
        }

        return Result.Ok(new MoneyFlowDto(from, to, result));
    }

    private static Sum Of(Dictionary<Guid, Sum> sums, Guid id)
    {
        if (!sums.TryGetValue(id, out var sum))
        {
            sum = new Sum();
            sums[id] = sum;
        }

        return sum;
    }

    /// <summary>A savings movement belongs to the line of the direct child of its root it sits under; what sits on the root itself is a line of its own.</summary>
    private static Guid SavingLine(CashflowTree tree, Guid categoryId)
    {
        var node = tree.Tree.Find(categoryId)!;
        while (node.ParentId is { } parent && tree.Tree.Find(parent) is { } up && up.ParentId is not null)
        {
            node = up;
        }

        return node.Id;
    }

    private static (int, string) Order(CashflowTree tree, Guid id) => tree.Tree.Find(id) is Category c ? (c.SortOrder, c.Name) : (int.MaxValue, "");
}

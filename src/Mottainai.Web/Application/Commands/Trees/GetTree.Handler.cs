using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Commands.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Trees;

public sealed class GetTreeHandler(IAppDbContext db) : IRequestHandler<GetTree, ValueTask<Result<IReadOnlyList<TreeNodeDto>>>>
{
    public async ValueTask<Result<IReadOnlyList<TreeNodeDto>>> Handle(GetTree request, CancellationToken cancellationToken)
    {
        var index = await TreeStore.LoadAsync(db, request.Kind, cancellationToken);
        var counts = await CountsAsync(request.Kind, cancellationToken);
        var totals = await TotalsAsync(request.Kind, index, cancellationToken);

        var items = new List<TreeNodeDto>();
        void Visit(ITreeNode node)
        {
            if (!request.IncludeArchived && !node.IsActive)
            {
                return;
            }

            items.Add(ToDto(node, index, counts.GetValueOrDefault(node.Id), totals.TryGetValue(node.Id, out var own) ? own : []));
            foreach (var child in index.ChildrenOf(node.Id).OrderBy(Order).ThenBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                Visit(child);
            }
        }

        foreach (var root in index.Roots.OrderBy(Order).ThenBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            Visit(root);
        }

        return Result.Ok<IReadOnlyList<TreeNodeDto>>(items);
    }

    private static int Order(ITreeNode node) => node is Category category ? category.SortOrder : 0;

    private static TreeNodeDto ToDto(ITreeNode node, TreeIndex index, int count, IReadOnlyList<AmountTotalDto> totals)
    {
        var category = node as Category;
        return new TreeNodeDto(
            node.Id,
            node.ParentId,
            node.Name,
            index.DisplayPath(node.Id),
            TreeIndex.Depth(node),
            category?.Key,
            category?.Kind.ToString(),
            category?.Nature?.ToString(),
            category is null ? null : index.EffectiveNature(node.Id)?.ToString(),
            category?.Color ?? (node as Tag)?.Color,
            node.IsActive,
            TreeStore.IsProtected(node),
            count,
            totals);
    }

    /// <summary>
    /// What the booked movements directly on each node add up to, one signed total per currency (pending movements are never in a figure, docs/decisions/0010). Internal transfers
    /// are left out, as everywhere else, except on a node of a Transfer tree, where they are what the node is about (the same rule as <see cref="NodeTotals"/>).
    /// </summary>
    private async Task<Dictionary<Guid, IReadOnlyList<AmountTotalDto>>> TotalsAsync(TreeKind kind, TreeIndex index, CancellationToken cancellationToken)
    {
        if (kind == TreeKind.Category)
        {
            var transferIds = index.Nodes.OfType<Category>().Where(c => c.Kind == CategoryKind.Transfer).Select(c => c.Id).ToHashSet();
            var rows = await db.Transactions
                .Where(t => t.CategoryId != null && t.Status == TransactionStatus.Booked && t.CardAccountId == null && (t.MovementType != MovementType.InternalTransfer || transferIds.Contains(t.CategoryId.Value)))
                .GroupBy(t => new { Id = t.CategoryId!.Value, t.Amount.Currency })
                .Select(g => new { g.Key.Id, g.Key.Currency, Total = g.Sum(t => t.Amount.Amount), Count = g.Count() })
                .ToListAsync(cancellationToken);
            return Shape(rows.Select(r => (r.Id, r.Currency.Code, r.Total, r.Count)));
        }

        var tagged = await db.TransactionTags
            .Join(db.Transactions.Where(t => t.Status == TransactionStatus.Booked && t.CardAccountId == null && t.MovementType != MovementType.InternalTransfer), tt => tt.TransactionId, t => t.Id, (tt, t) => new { tt.TagId, t.Amount.Currency, t.Amount.Amount })
            .GroupBy(x => new { x.TagId, x.Currency })
            .Select(g => new { g.Key.TagId, g.Key.Currency, Total = g.Sum(x => x.Amount), Count = g.Count() })
            .ToListAsync(cancellationToken);
        return Shape(tagged.Select(r => (r.TagId, r.Currency.Code, r.Total, r.Count)));
    }

    private static Dictionary<Guid, IReadOnlyList<AmountTotalDto>> Shape(IEnumerable<(Guid Id, string Currency, decimal Total, int Count)> rows) =>
        rows.GroupBy(r => r.Id).ToDictionary(
            g => g.Key,
            g => (IReadOnlyList<AmountTotalDto>)[.. g.OrderBy(r => r.Currency, StringComparer.Ordinal).Select(r => new AmountTotalDto(r.Currency, decimal.Round(r.Total, 2), r.Count))]);

    /// <summary>Movements directly assigned to each node (booked or pending, never the ones a booked movement replaced or that were cancelled).</summary>
    private async Task<Dictionary<Guid, int>> CountsAsync(TreeKind kind, CancellationToken cancellationToken)
    {
        if (kind == TreeKind.Category)
        {
            var rows = await db.Transactions
                .Where(t => t.CategoryId != null && (t.Status == TransactionStatus.Booked || t.Status == TransactionStatus.Pending))
                .GroupBy(t => t.CategoryId!.Value)
                .Select(g => new { Id = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);
            return rows.ToDictionary(r => r.Id, r => r.Count);
        }

        var tags = await db.TransactionTags.GroupBy(t => t.TagId).Select(g => new { Id = g.Key, Count = g.Count() }).ToListAsync(cancellationToken);
        return tags.ToDictionary(r => r.Id, r => r.Count);
    }
}

using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Classification;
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

        var items = new List<TreeNodeDto>();
        void Visit(ITreeNode node)
        {
            if (!request.IncludeArchived && !node.IsActive)
            {
                return;
            }

            items.Add(ToDto(node, index, counts.GetValueOrDefault(node.Id)));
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

    private static TreeNodeDto ToDto(ITreeNode node, TreeIndex index, int count)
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
            count);
    }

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

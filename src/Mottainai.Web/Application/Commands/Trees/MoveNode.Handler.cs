using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Trees;

public sealed class MoveNodeHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock) : IRequestHandler<MoveNode, ValueTask<Result>>
{
    private static readonly HashSet<CategoryKind> TypedKinds = [CategoryKind.Transfer, CategoryKind.Saving, CategoryKind.Refund];

    public async ValueTask<Result> Handle(MoveNode request, CancellationToken cancellationToken)
    {
        var index = await TreeStore.LoadAsync(db, request.Kind, cancellationToken);
        var node = index.Find(request.Id);
        if (node is null)
        {
            return Result.Fail(ErrorKind.NotFound, "node-not-found");
        }

        if (TreeStore.IsProtected(node))
        {
            return Result.Fail(ErrorKind.Conflict, "node-protected");
        }

        ITreeNode? parent = null;
        if (request.NewParentId is { } parentId)
        {
            parent = index.Find(parentId);
            if (parent is null)
            {
                return Result.Fail(ErrorKind.NotFound, "parent-not-found");
            }

            if (!parent.IsActive)
            {
                return Result.Fail(ErrorKind.Conflict, "parent-archived");
            }

            // A node cannot become its own ancestor.
            if (index.IsSelfOrDescendant(parent.Id, node.Id))
            {
                return Result.Fail(ErrorKind.Invalid, "cycle");
            }
        }

        if (node.ParentId == request.NewParentId)
        {
            return Result.Ok();
        }

        if (index.ChildNamed(request.NewParentId, node.Name) is { } sibling && sibling.Id != node.Id)
        {
            return Result.Fail(ErrorKind.Conflict, "duplicate-name");
        }

        var subtree = index.Subtree(node.Id);
        var newDepth = (parent is null ? 0 : TreeIndex.Depth(parent)) + subtree.Max(n => TreeIndex.Depth(n) - TreeIndex.Depth(node) + 1);
        if (newDepth > TreeRules.MaxDepth)
        {
            return Result.Fail(ErrorKind.Invalid, "max-depth");
        }

        // A transfer, saving or refund category implies its movements' type, and a move changes the kind of the whole subtree: with movements on it that would leave their types wrong,
        // so they are merged or reclassified (a recorded change set) instead.
        if (request.Kind == TreeKind.Category && parent is Category newParent && node is Category moving && moving.Kind != newParent.Kind
            && (TypedKinds.Contains(moving.Kind) || TypedKinds.Contains(newParent.Kind)))
        {
            var ids = subtree.Select(n => n.Id).ToList();
            if (await db.Transactions.AnyAsync(t => t.CategoryId != null && ids.Contains(t.CategoryId.Value), cancellationToken))
            {
                return Result.Fail(ErrorKind.Conflict, "kind-change-has-movements");
            }
        }

        TreeMutations.Reparent(index, node, parent);

        db.AuditLog.Add(AuditEntries.Create(current.UserId, "tree.node.moved", clock.GetUtcNow(), request.Kind.ToString(), node.Id.ToString(), new { origin = request.Origin.ToString(), parent = request.NewParentId, nodes = subtree.Count }));

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Result.Fail(ErrorKind.Conflict, "duplicate-name");
        }

        return Result.Ok();
    }
}

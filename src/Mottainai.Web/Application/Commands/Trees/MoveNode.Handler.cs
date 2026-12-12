using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.Trees;

public sealed class MoveNodeHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock) : IRequestHandler<MoveNode, ValueTask<Result>>
{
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

        var oldPath = node.Path;
        var newPath = parent is null ? TreePaths.Root(node.Id) : TreePaths.Child(parent.Path, node.Id);
        foreach (var member in subtree)
        {
            member.Path = newPath + member.Path[oldPath.Length..];
        }

        node.ParentId = request.NewParentId;

        // A category always has the kind of the root of its tree: the moved subtree follows its new parent (a top-level node keeps its own).
        if (parent is Category newParent)
        {
            foreach (var category in subtree.OfType<Category>())
            {
                category.Kind = newParent.Kind;
            }
        }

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

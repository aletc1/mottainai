using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Trees;

public sealed class ArchiveNodeHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock) : IRequestHandler<ArchiveNode, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(ArchiveNode request, CancellationToken cancellationToken)
    {
        var index = await TreeStore.LoadAsync(db, request.Kind, cancellationToken);
        var node = index.Find(request.Id);
        if (node is null)
        {
            return Result.Fail(ErrorKind.NotFound, "node-not-found");
        }

        var subtree = index.Subtree(node.Id);
        if (request.Archive && subtree.Any(TreeStore.IsProtected))
        {
            return Result.Fail(ErrorKind.Conflict, "node-protected");
        }

        if (!request.Archive && node.ParentId is { } parentId && index.Find(parentId) is { IsActive: false })
        {
            return Result.Fail(ErrorKind.Conflict, "parent-archived");
        }

        // Archiving hides the whole subtree; restoring brings back the node itself only, so a child that was archived on its own earlier is not reactivated by surprise.
        var changed = request.Archive ? subtree : [node];
        foreach (var member in changed)
        {
            member.IsActive = !request.Archive;
        }

        db.AuditLog.Add(AuditEntries.Create(current.UserId, request.Archive ? "tree.node.archived" : "tree.node.unarchived", clock.GetUtcNow(), request.Kind.ToString(), node.Id.ToString(), new { origin = request.Origin.ToString(), nodes = changed.Count }));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok();
    }
}

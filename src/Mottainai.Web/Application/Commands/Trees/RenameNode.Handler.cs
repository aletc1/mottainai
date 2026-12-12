using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Trees;

public sealed class RenameNodeHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock) : IRequestHandler<RenameNode, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(RenameNode request, CancellationToken cancellationToken)
    {
        if (!TreeRules.IsValidName(request.Name))
        {
            return Result.Fail(ErrorKind.Invalid, "invalid-name");
        }

        var name = request.Name.Trim();
        var index = await TreeStore.LoadAsync(db, request.Kind, cancellationToken);
        var node = index.Find(request.Id);
        if (node is null)
        {
            return Result.Fail(ErrorKind.NotFound, "node-not-found");
        }

        if (index.ChildNamed(node.ParentId, name) is { } sibling && sibling.Id != node.Id)
        {
            return Result.Fail(ErrorKind.Conflict, "duplicate-name");
        }

        node.Name = name;
        db.AuditLog.Add(AuditEntries.Create(current.UserId, "tree.node.renamed", clock.GetUtcNow(), request.Kind.ToString(), node.Id.ToString(), new { origin = request.Origin.ToString() }));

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

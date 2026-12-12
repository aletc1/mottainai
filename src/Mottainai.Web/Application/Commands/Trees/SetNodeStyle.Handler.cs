using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Trees;

public sealed class SetNodeStyleHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock) : IRequestHandler<SetNodeStyle, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(SetNodeStyle request, CancellationToken cancellationToken)
    {
        if (!TreeRules.IsValidColour(request.Color) || (request.Kind == TreeKind.Tag && (request.Nature is not null || request.InheritNature)) || (request.Nature is not null && request.InheritNature))
        {
            return Result.Fail(ErrorKind.Invalid, "invalid-style");
        }

        var index = await TreeStore.LoadAsync(db, request.Kind, cancellationToken);
        var node = index.Find(request.Id);
        if (node is null)
        {
            return Result.Fail(ErrorKind.NotFound, "node-not-found");
        }

        switch (node)
        {
            case Category category:
                category.Color = request.Color;
                if (request.InheritNature)
                {
                    category.Nature = null;
                }
                else if (request.Nature is { } nature)
                {
                    category.Nature = nature;
                }

                break;
            case Tag tag:
                tag.Color = request.Color;
                break;
        }

        db.AuditLog.Add(AuditEntries.Create(current.UserId, "tree.node.styled", clock.GetUtcNow(), request.Kind.ToString(), node.Id.ToString(), new { origin = request.Origin.ToString() }));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok();
    }
}

using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Trees;

public sealed class CreateNodeHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock) : IRequestHandler<CreateNode, ValueTask<Result<CreatedNodeDto>>>
{
    public async ValueTask<Result<CreatedNodeDto>> Handle(CreateNode request, CancellationToken cancellationToken)
    {
        var hasName = !string.IsNullOrWhiteSpace(request.Name);
        var hasPath = !string.IsNullOrWhiteSpace(request.Path);
        if (hasName == hasPath || !TreeRules.IsValidColour(request.Color) || (request.Kind == TreeKind.Tag && (request.Nature is not null || request.CategoryKind is not null)))
        {
            return Result.Fail<CreatedNodeDto>(ErrorKind.Invalid, "invalid-node");
        }

        var segments = hasPath ? TreeIndex.SplitPath(request.Path!) : [request.Name!.Trim()];
        if (segments.Count == 0 || segments.Any(s => !TreeRules.IsValidName(s)))
        {
            return Result.Fail<CreatedNodeDto>(ErrorKind.Invalid, "invalid-name");
        }

        var index = await TreeStore.LoadAsync(db, request.Kind, cancellationToken);
        ITreeNode? parent = null;
        if (request.ParentId is { } parentId)
        {
            parent = index.Find(parentId);
            if (parent is null)
            {
                return Result.Fail<CreatedNodeDto>(ErrorKind.NotFound, "parent-not-found");
            }

            if (!parent.IsActive)
            {
                return Result.Fail<CreatedNodeDto>(ErrorKind.Conflict, "parent-archived");
            }
        }

        var created = new List<ITreeNode>();
        var names = new List<string>(parent is null ? [] : index.DisplayPath(parent.Id).Split(TreeIndex.Separator));
        for (var i = 0; i < segments.Count; i++)
        {
            names.Add(segments[i]);
            var existing = created.Count == 0 ? index.ChildNamed(parent?.Id, segments[i]) : null;
            if (existing is not null)
            {
                if (!existing.IsActive)
                {
                    return Result.Fail<CreatedNodeDto>(ErrorKind.Conflict, "node-archived");
                }

                parent = existing;
                continue;
            }

            if ((parent is null ? 1 : TreeIndex.Depth(parent) + 1) > TreeRules.MaxDepth)
            {
                return Result.Fail<CreatedNodeDto>(ErrorKind.Invalid, "max-depth");
            }

            if (index.Nodes.Count + created.Count >= TreeRules.MaxNodes)
            {
                return Result.Fail<CreatedNodeDto>(ErrorKind.Invalid, "tree-too-large");
            }

            var leaf = i == segments.Count - 1;
            var node = NewNode(request, index, parent, segments[i], leaf);
            TreeStore.Add(db, node);
            created.Add(node);
            parent = node;
        }

        var target = parent!;
        if (created.Count > 0)
        {
            try
            {
                db.AuditLog.Add(AuditEntries.Create(current.UserId, "tree.node.created", clock.GetUtcNow(), request.Kind.ToString(), target.Id.ToString(), new { origin = request.Origin.ToString(), created = created.Select(n => n.Id) }));
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Someone created the same name between the read and the save.
                return Result.Fail<CreatedNodeDto>(ErrorKind.Conflict, "duplicate-name");
            }
        }

        return Result.Ok(new CreatedNodeDto(target.Id, string.Join(TreeIndex.Separator, names), created.Contains(target), [.. created.Select(n => n.Id)]));
    }

    private static ITreeNode NewNode(CreateNode request, TreeIndex index, ITreeNode? parent, string name, bool leaf)
    {
        if (request.Kind == TreeKind.Tag)
        {
            var tag = new Tag { Name = name, ParentId = parent?.Id, Color = leaf ? request.Color : null };
            tag.Path = parent is null ? TreePaths.Root(tag.Id) : TreePaths.Child(parent.Path, tag.Id);
            return tag;
        }

        // A child has the kind of its tree; only a new top-level category chooses one.
        var kind = parent is Category parentCategory ? parentCategory.Kind : request.CategoryKind ?? CategoryKind.Expense;
        var next = index.ChildrenOf(parent?.Id).OfType<Category>().Select(c => c.SortOrder).DefaultIfEmpty(0).Max() + 10;
        var category = new Category { Name = name, ParentId = parent?.Id, Kind = kind, Nature = leaf ? request.Nature : null, Color = leaf ? request.Color : null, SortOrder = next };
        category.Path = parent is null ? TreePaths.Root(category.Id) : TreePaths.Child(parent.Path, category.Id);
        return category;
    }
}

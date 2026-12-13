using DispatchR;
using Mottainai.Web.Application.Commands.Trees;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Mcp;

/// <summary>The category and tag write tools are the same operations on two trees; this is the one place that does them. Tree edits apply at once and move no movement.</summary>
public static class McpTreeEdits
{
    public static async Task<object> CreateAsync(IMediator mediator, McpTreePaths paths, TreeKind kind, string path, CategoryKind? categoryKind, CategoryNature? nature, string? color, CancellationToken cancellationToken)
    {
        var created = (await mediator.Send(new CreateNode(kind, null, null, path, categoryKind, nature, color, ChangeOrigin.Mcp), cancellationToken)).Unwrap();
        return new { id = created.Id, path = created.Path, created = created.Created, nodesCreated = created.CreatedIds.Count };
    }

    public static async Task<object> UpdateAsync(
        IMediator mediator, McpTreePaths paths, TreeKind kind, Guid? id, string? path, string? rename, string? moveToParentPath, bool moveToTopLevel,
        bool? archive, string? color, string? nature, bool inheritNature, CancellationToken cancellationToken)
    {
        var nodeId = await paths.ResolveAsync(kind, path, id, "node", cancellationToken)
            ?? throw McpRefusals.Refuse("both-or-neither", "give the node's path or id");
        var node = (await paths.NodesAsync(kind, cancellationToken)).Single(n => n.Id == nodeId);

        var styling = color is not null || nature is not null || inheritNature;
        var moving = moveToParentPath is not null || moveToTopLevel;
        if (moveToParentPath is not null && moveToTopLevel)
        {
            throw McpRefusals.Refuse("both-or-neither", "moveToParentPath or moveToTopLevel, not both");
        }

        if (new[] { rename is not null, moving, archive is not null, styling }.Count(x => x) != 1)
        {
            throw McpRefusals.Refuse("both-or-neither", "one change per call: rename, move, archive or style (color / nature)");
        }

        if (rename is not null)
        {
            (await mediator.Send(new RenameNode(kind, nodeId, rename, ChangeOrigin.Mcp), cancellationToken)).Unwrap();
        }
        else if (moving)
        {
            Guid? parent = moveToTopLevel ? null : await paths.ResolveAsync(kind, moveToParentPath, null, "moveToParent", cancellationToken);
            (await mediator.Send(new MoveNode(kind, nodeId, parent, ChangeOrigin.Mcp), cancellationToken)).Unwrap();
        }
        else if (archive is { } archived)
        {
            (await mediator.Send(new ArchiveNode(kind, nodeId, archived, ChangeOrigin.Mcp), cancellationToken)).Unwrap();
        }
        else
        {
            CategoryNature? newNature = node.Nature is null ? null : Enum.Parse<CategoryNature>(node.Nature, ignoreCase: true);
            if (nature is not null)
            {
                newNature = Enum.TryParse<CategoryNature>(nature, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
                    ? parsed
                    : throw McpRefusals.Refuse("invalid-style", "nature must be Fixed, Essential, Discretionary or Variable");
            }

            // An empty colour clears it; an absent one keeps what is there.
            var newColor = color is null ? node.Color : color.Length == 0 ? null : color;
            (await mediator.Send(new SetNodeStyle(kind, nodeId, newColor, inheritNature ? null : newNature, inheritNature, ChangeOrigin.Mcp), cancellationToken)).Unwrap();
        }

        paths.Reload();
        var updated = (await paths.NodesAsync(kind, cancellationToken)).Single(n => n.Id == nodeId);
        return McpMapper.TreeNode(updated);
    }

    public static CategoryKind? ParseKind(string? kind) =>
        kind is null ? null : Enum.TryParse<CategoryKind>(kind, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) ? parsed : throw McpRefusals.Refuse("invalid-node", "kind must be Expense, Income, Transfer, Saving or Refund");

    public static CategoryNature? ParseNature(string? nature) =>
        nature is null ? null : Enum.TryParse<CategoryNature>(nature, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) ? parsed : throw McpRefusals.Refuse("invalid-style", "nature must be Fixed, Essential, Discretionary or Variable");
}

using System.ComponentModel;
using DispatchR;
using ModelContextProtocol.Server;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Mcp.Tools;

/// <summary>Categories and tags. These apply at once (they are the person's structure, audited) and never move a movement: reclassifying goes through propose_reclassification.</summary>
[McpServerToolType]
public sealed class TreeWriteTools(IMediator mediator, McpTreePaths paths)
{
    [McpServerTool(Name = "create_category", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [McpAccess(McpAccess.Write)]
    [Description("Creates a category by path (\"Housekeeping/Salary\"), creating any missing ancestors. Applies at once and moves no movement; if it already exists it is returned unchanged. A new top-level category can have a kind (Expense by default); a child takes its parent's kind. Colour looks like #1a2b3c.")]
    public Task<object> CreateCategory(
        [Description("The full path of the category.")] string path,
        [Description("Expense, Income, Transfer, Saving or Refund. Top-level only.")] string? kind = null,
        [Description("Fixed, Essential, Discretionary or Variable (spending that follows income: income tax, VAT). Omitted: inherited from the parent.")] string? nature = null,
        [Description("A colour like #1a2b3c.")] string? color = null,
        CancellationToken cancellationToken = default) =>
        McpTreeEdits.CreateAsync(mediator, paths, TreeKind.Category, path, McpTreeEdits.ParseKind(kind), McpTreeEdits.ParseNature(nature), color, cancellationToken);

    [McpServerTool(Name = "update_category", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [McpAccess(McpAccess.Write)]
    [Description("Changes one category, one change per call: rename, move (to a parent path or to the top level), archive or restore (archive true or false), or style (color, nature, or inheritNature). Identify it by path or id. Applies at once and moves no movement. There is no merge: reclassify its movements with propose_reclassification, then archive it.")]
    public Task<object> UpdateCategory(
        [Description("The category's path.")] string? path = null,
        [Description("Or its id.")] Guid? id = null,
        [Description("The new name (not a path).")] string? rename = null,
        [Description("Move it under this parent path.")] string? moveToParentPath = null,
        [Description("Move it to the top level.")] bool moveToTopLevel = false,
        [Description("true archives it with its subtree (history kept), false restores it.")] bool? archive = null,
        [Description("A colour like #1a2b3c; an empty string clears it.")] string? color = null,
        [Description("Fixed, Essential, Discretionary or Variable (spending that follows income: income tax, VAT).")] string? nature = null,
        [Description("Take the parent's nature again.")] bool inheritNature = false,
        CancellationToken cancellationToken = default) =>
        McpTreeEdits.UpdateAsync(mediator, paths, TreeKind.Category, id, path, rename, moveToParentPath, moveToTopLevel, archive, color, nature, inheritNature, cancellationToken);

    [McpServerTool(Name = "create_tag", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [McpAccess(McpAccess.Write)]
    [Description("Creates a tag by path (\"Taxes/Social security\"), creating any missing ancestors. Applies at once and moves no movement; if it already exists it is returned unchanged.")]
    public Task<object> CreateTag(
        [Description("The full path of the tag.")] string path,
        [Description("A colour like #1a2b3c.")] string? color = null,
        CancellationToken cancellationToken = default) =>
        McpTreeEdits.CreateAsync(mediator, paths, TreeKind.Tag, path, null, null, color, cancellationToken);

    [McpServerTool(Name = "update_tag", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [McpAccess(McpAccess.Write)]
    [Description("Changes one tag, one change per call: rename, move, archive or restore, or colour. Identify it by path or id. Applies at once and moves no movement.")]
    public Task<object> UpdateTag(
        [Description("The tag's path.")] string? path = null,
        [Description("Or its id.")] Guid? id = null,
        [Description("The new name (not a path).")] string? rename = null,
        [Description("Move it under this parent path.")] string? moveToParentPath = null,
        [Description("Move it to the top level.")] bool moveToTopLevel = false,
        [Description("true archives it with its subtree, false restores it.")] bool? archive = null,
        [Description("A colour like #1a2b3c; an empty string clears it.")] string? color = null,
        CancellationToken cancellationToken = default) =>
        McpTreeEdits.UpdateAsync(mediator, paths, TreeKind.Tag, id, path, rename, moveToParentPath, moveToTopLevel, archive, color, null, false, cancellationToken);
}

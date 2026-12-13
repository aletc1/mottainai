using System.ComponentModel;
using DispatchR;
using ModelContextProtocol.Server;
using Mottainai.Web.Application.Commands.Trees;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Mcp.Tools;

[McpServerToolType]
public sealed class TreeTools(IMediator mediator)
{
    [McpServerTool(Name = "get_category_tree", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [McpAccess(McpAccess.Read)]
    [Description("The family's category tree, parents before children. A movement has exactly one category. 'movements' counts those assigned directly to the node (not its subtree). Built-in nodes cannot be moved or archived.")]
    public async Task<object> GetCategoryTree([Description("Include archived nodes.")] bool includeArchived = false, CancellationToken cancellationToken = default) =>
        (await mediator.Send(new GetTree(TreeKind.Category, includeArchived), cancellationToken)).Unwrap().Select(McpMapper.TreeNode);

    [McpServerTool(Name = "get_tag_tree", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [McpAccess(McpAccess.Read)]
    [Description("The family's tag tree, parents before children. A movement can carry many tags, so a tag's total can overlap with its siblings'.")]
    public async Task<object> GetTagTree([Description("Include archived nodes.")] bool includeArchived = false, CancellationToken cancellationToken = default) =>
        (await mediator.Send(new GetTree(TreeKind.Tag, includeArchived), cancellationToken)).Unwrap().Select(McpMapper.TreeNode);
}

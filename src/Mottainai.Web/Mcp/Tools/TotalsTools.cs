using System.ComponentModel;
using DispatchR;
using Mottainai.Web.Application.Classification;
using ModelContextProtocol.Server;
using Mottainai.Web.Application.Commands.Classification;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Mcp.Tools;

[McpServerToolType]
public sealed class TotalsTools(IMediator mediator, McpTreePaths paths)
{
    [McpServerTool(Name = "spending_summary", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [McpAccess(McpAccess.Read)]
    [Description("The total of a category or tag node for a period, with the breakdown by its direct children (the subtree is included). Without a node it covers the whole tree and also reports what is uncategorised. For figures per account or per person, call again with accountId or holderUserId. Computed by the application: quote these numbers, never recompute them.")]
    public async Task<object> SpendingSummary(
        [Description("category or tag.")] string tree = "category",
        [Description("A node path such as Housekeeping. Omit for the whole tree.")] string? path = null,
        [Description("A node id, instead of path.")] Guid? nodeId = null,
        [Description("First booking date, inclusive.")] DateOnly? from = null,
        [Description("Last booking date, inclusive.")] DateOnly? to = null,
        [Description("Only this account.")] Guid? accountId = null,
        [Description("Only this person's share of the accounts they hold.")] Guid? holderUserId = null,
        CancellationToken cancellationToken = default)
    {
        var kind = ParseTree(tree);
        var node = await paths.ResolveAsync(kind, path, nodeId, "node", cancellationToken);
        var summary = (await mediator.Send(new GetNodeSummary(new TotalsScope(kind, node, from, to, holderUserId, accountId)), cancellationToken)).Unwrap();

        return new
        {
            tree = summary.Kind,
            nodeId = summary.NodeId,
            path = summary.Path,
            from = summary.From,
            to = summary.To,
            totals = summary.Totals.Select(McpMapper.Total),
            pending = summary.Pending.Select(McpMapper.Total),
            breakdown = summary.Breakdown.Select(McpMapper.Breakdown),
            childrenOverlap = summary.ChildrenOverlap,
            overlapCount = summary.OverlapCount,
            note = McpNotes.Totals,
        };
    }

    [McpServerTool(Name = "category_evolution", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [McpAccess(McpAccess.Read)]
    [Description("A node's totals over time, by month or year, optionally split by its direct children in each period (for example Housekeeping per year split into Salary and Taxes). A bucket marked partial is not fully covered: the history starts inside it, it is still running, or the range cuts it. Computed by the application.")]
    public async Task<object> CategoryEvolution(
        [Description("category or tag.")] string tree = "category",
        [Description("A node path. Omit for the whole tree.")] string? path = null,
        [Description("A node id, instead of path.")] Guid? nodeId = null,
        [Description("month or year.")] string granularity = "year",
        [Description("Split each period by the node's direct children.")] bool breakdown = true,
        [Description("First booking date, inclusive. Defaults to the first movement.")] DateOnly? from = null,
        [Description("Last booking date, inclusive. Defaults to today.")] DateOnly? to = null,
        [Description("Only this account.")] Guid? accountId = null,
        [Description("Only this person's share.")] Guid? holderUserId = null,
        CancellationToken cancellationToken = default)
    {
        var kind = ParseTree(tree);
        var node = await paths.ResolveAsync(kind, path, nodeId, "node", cancellationToken);
        var evolution = (await mediator.Send(new GetNodeEvolution(new TotalsScope(kind, node, from, to, holderUserId, accountId), granularity, breakdown), cancellationToken)).Unwrap();

        return new
        {
            tree = evolution.Kind,
            nodeId = evolution.NodeId,
            path = evolution.Path,
            granularity = evolution.Granularity,
            childrenOverlap = evolution.ChildrenOverlap,
            buckets = evolution.Buckets.Select(b => new
            {
                period = b.Period,
                start = b.Start,
                end = b.End,
                partial = b.Partial ? true : (bool?)null,
                totals = b.Totals.Select(McpMapper.Total),
                breakdown = b.Breakdown.Count == 0 ? null : b.Breakdown.Select(McpMapper.Breakdown),
            }),
            note = McpNotes.Totals,
        };
    }

    private static TreeKind ParseTree(string tree) => tree.ToLowerInvariant() switch
    {
        "category" or "categories" => TreeKind.Category,
        "tag" or "tags" => TreeKind.Tag,
        _ => throw McpRefusals.Refuse("both-or-neither", "tree must be category or tag"),
    };
}

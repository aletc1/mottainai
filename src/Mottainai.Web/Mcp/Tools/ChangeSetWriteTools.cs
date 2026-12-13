using System.ComponentModel;
using DispatchR;
using ModelContextProtocol.Server;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Mcp.Tools;

[McpServerToolType]
public sealed class ChangeSetWriteTools(IMediator mediator, McpTreePaths paths, IClassificationSettings settings)
{
    private const int SkippedShown = 50;

    [McpServerTool(Name = "apply_change_set", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [McpAccess(McpAccess.Write)]
    [Description("Applies a DRAFT change set, atomically. Call it only after the person has seen the diff and agreed. Movements that changed since the draft are skipped and listed, never overwritten. Applying an applied set returns it unchanged. A draft expires 15 minutes after it was proposed; a draft proposed in the app with more than 2,000 movements cannot be applied from here.")]
    public async Task<object> ApplyChangeSet([Description("The change set id.")] Guid id, CancellationToken cancellationToken = default)
    {
        var current = (await mediator.Send(new GetChangeSet(id), cancellationToken)).Unwrap();
        if (current.Status == "Draft" && current.ItemCount > settings.MaxItems(ChangeOrigin.Mcp))
        {
            throw McpRefusals.Refuse("not-for-mcp");
        }

        return await ShapeAsync((await mediator.Send(new ApplyChangeSet(id, ChangeOrigin.Mcp), cancellationToken)).Unwrap(), cancellationToken);
    }

    [McpServerTool(Name = "undo_change_set", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [McpAccess(McpAccess.Write)]
    [Description("Undoes an applied change set: each movement goes back to how it was, unless somebody changed it since (those are left as they are and listed). Undoing an undone set returns it unchanged. Merges cannot be undone.")]
    public async Task<object> UndoChangeSet([Description("The change set id.")] Guid id, CancellationToken cancellationToken = default) =>
        await ShapeAsync((await mediator.Send(new UndoChangeSet(id, ChangeOrigin.Mcp), cancellationToken)).Unwrap(), cancellationToken);

    private async Task<object> ShapeAsync(ChangeSetDto set, CancellationToken cancellationToken) => new
    {
        id = set.Id,
        status = set.Status,
        items = set.ItemCount,
        skipped = set.SkippedCount,
        skippedSample = set.Skipped.Take(SkippedShown).Select(s => new { transactionId = s.TransactionId, reason = s.Code }),
        skippedNote = set.SkippedCount > SkippedShown ? $"Only the first {SkippedShown} skipped movements are listed; list_change_sets with this id pages through every item." : null,
        summary = await McpMapper.SummaryAsync(set.Summary, paths, cancellationToken),
    };
}

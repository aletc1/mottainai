using System.ComponentModel;
using DispatchR;
using ModelContextProtocol.Server;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Mcp.Tools;

[McpServerToolType]
public sealed class ReclassificationTools(IMediator mediator, McpTreePaths paths)
{
    [McpServerTool(Name = "propose_reclassification", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [McpAccess(McpAccess.Write)]
    [Description("PROPOSES a bulk reclassification and changes nothing: it returns a DRAFT change set with the diff (counts and totals per category and tag) and a sample of rows. Show it to the person; only if they agree call apply_change_set. Choose the movements with transactionIds OR with filters (not both). Say what to set: a category (path or id), a movement type, tags to add or remove by path, or resetToAutomatic (cannot be combined with a category or type). What a person sets here is locked against rules. The draft expires after 15 minutes and may hold at most 2,000 movements.")]
    public async Task<object> ProposeReclassification(
        [Description("Specific movement ids (at most 2,000). Instead of the filters below.")] Guid[]? transactionIds = null,
        [Description("Filter: case-insensitive text in the description or counterparty.")] string? text = null,
        [Description("Filter: first booking date (yyyy-MM-dd).")] DateOnly? from = null,
        [Description("Filter: last booking date (yyyy-MM-dd).")] DateOnly? to = null,
        [Description("Filter: account id.")] Guid? accountId = null,
        [Description("Filter: accounts held by this user id.")] Guid? holderUserId = null,
        [Description("Filter: current category path (subtree included).")] string? filterCategoryPath = null,
        [Description("Filter: current category id.")] Guid? filterCategoryId = null,
        [Description("Filter: only movements with no category.")] bool uncategorised = false,
        [Description("Filter: tag path (subtree included).")] string? filterTagPath = null,
        [Description("Filter: tag id.")] Guid? filterTagId = null,
        [Description("Filter: smallest signed amount.")] decimal? minAmount = null,
        [Description("Filter: largest signed amount.")] decimal? maxAmount = null,
        [Description("Filter: debit or credit.")] string? sign = null,
        [Description("Filter: current movement type.")] string? currentMovementType = null,
        [Description("Filter: Booked, Pending, Superseded or Cancelled.")] string? status = null,
        [Description("Filter: only booked movements the bank stopped returning.")] bool missingFromSource = false,
        [Description("Set: the new category path.")] string? setCategoryPath = null,
        [Description("Set: or the new category id.")] Guid? setCategoryId = null,
        [Description("Set: Income, Expense, InternalTransfer, Refund, Saving or DebtPayment.")] string? setMovementType = null,
        [Description("Set: tag paths to add.")] string[]? addTagPaths = null,
        [Description("Set: tag paths to remove.")] string[]? removeTagPaths = null,
        [Description("Set: clear the person's lock so rules and the merchant-category map decide again.")] bool resetToAutomatic = false,
        CancellationToken cancellationToken = default)
    {
        var hasFilter = text is not null || from is not null || to is not null || accountId is not null || holderUserId is not null || filterCategoryPath is not null
            || filterCategoryId is not null || uncategorised || filterTagPath is not null || filterTagId is not null || minAmount is not null || maxAmount is not null
            || sign is not null || currentMovementType is not null || status is not null || missingFromSource;
        if ((transactionIds is { Length: > 0 }) == hasFilter)
        {
            throw McpRefusals.Refuse("invalid-selection");
        }

        TransactionFilter? filter = null;
        if (hasFilter)
        {
            filter = new TransactionFilter(
                text, from, to, accountId, holderUserId,
                await paths.ResolveAsync(TreeKind.Category, filterCategoryPath, filterCategoryId, "filterCategory", cancellationToken), uncategorised,
                await paths.ResolveAsync(TreeKind.Tag, filterTagPath, filterTagId, "filterTag", cancellationToken),
                minAmount, maxAmount, sign?.ToLowerInvariant(),
                ParseEnum<MovementType>(currentMovementType, "invalid-movement-type"), ParseEnum<TransactionStatus>(status, "invalid-status"), missingFromSource);
        }

        var change = new ManualChange(
            await paths.ResolveAsync(TreeKind.Category, setCategoryPath, setCategoryId, "setCategory", cancellationToken),
            ParseEnum<MovementType>(setMovementType, "invalid-movement-type"),
            await TagIdsAsync(addTagPaths, cancellationToken),
            await TagIdsAsync(removeTagPaths, cancellationToken),
            resetToAutomatic);

        var proposed = await mediator.Send(new ProposeReclassification(transactionIds is { Length: > 0 } ? transactionIds : null, filter, change, ChangeOrigin.Mcp), cancellationToken);
        if (proposed.Code == "nothing-to-change")
        {
            return new { changeSet = (object?)null, nothingToChange = true, note = McpRefusals.Describe("nothing-to-change") };
        }

        return await McpDrafts.ShapeAsync(mediator, paths, proposed.Unwrap(), cancellationToken);
    }

    private async Task<IReadOnlyList<Guid>> TagIdsAsync(string[]? tagPaths, CancellationToken cancellationToken)
    {
        var ids = new List<Guid>();
        foreach (var tagPath in tagPaths ?? [])
        {
            ids.Add(await paths.ResolveAsync(TreeKind.Tag, tagPath, null, "tag", cancellationToken) ?? throw McpRefusals.Refuse("path-not-found", "empty tag path"));
        }

        return ids;
    }

    private static T? ParseEnum<T>(string? value, string code)
        where T : struct, Enum =>
        string.IsNullOrWhiteSpace(value) ? null : Enum.TryParse<T>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) ? parsed : throw McpRefusals.Refuse(code);
}

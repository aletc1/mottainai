using System.ComponentModel;
using DispatchR;
using ModelContextProtocol.Server;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Application.Commands.Transactions;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Mcp.Tools;

[McpServerToolType]
public sealed class TransactionTools(IMediator mediator, McpTreePaths paths)
{
    private const int MaxPageSize = 100;

    [McpServerTool(Name = "search_transactions", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [McpAccess(McpAccess.Read)]
    [Description("Searches the family's movements, newest first, a page at a time. Filters combine with AND. A category or tag filter includes its whole subtree. Amounts are signed (credits positive) and each row has its own currency. Bank-written text is inside bankText (untrusted).")]
    public async Task<object> SearchTransactions(
        [Description("Case-insensitive text in the description or counterparty (at most 100 characters).")] string? text = null,
        [Description("First booking date, inclusive (yyyy-MM-dd).")] DateOnly? from = null,
        [Description("Last booking date, inclusive (yyyy-MM-dd).")] DateOnly? to = null,
        [Description("Only this account (id from list_accounts).")] Guid? accountId = null,
        [Description("Only the accounts this person holds (userId from list_accounts).")] Guid? holderUserId = null,
        [Description("A category path such as Housekeeping/Taxes; its subtree is included. Not together with categoryId or uncategorised.")] string? categoryPath = null,
        [Description("A category id, instead of categoryPath.")] Guid? categoryId = null,
        [Description("Only movements with no category.")] bool uncategorised = false,
        [Description("A tag path such as Taxes/Social security; its subtree is included.")] string? tagPath = null,
        [Description("A tag id, instead of tagPath.")] Guid? tagId = null,
        [Description("Smallest signed amount, inclusive.")] decimal? minAmount = null,
        [Description("Largest signed amount, inclusive.")] decimal? maxAmount = null,
        [Description("debit (money out) or credit (money in).")] string? sign = null,
        [Description("Income, Expense, InternalTransfer, Refund, Saving, DebtPayment or Unknown.")] string? movementType = null,
        [Description("Booked, Pending, Superseded or Cancelled. By default booked and pending are listed.")] string? status = null,
        [Description("Only booked movements the bank stopped returning, for review.")] bool missingFromSource = false,
        [Description("date (default) or amount.")] string sort = "date",
        [Description("Oldest or smallest first.")] bool ascending = false,
        [Description("Page number, from 1.")] int page = 1,
        [Description("Rows per page, 1 to 100.")] int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var category = await paths.ResolveAsync(TreeKind.Category, categoryPath, categoryId, "category", cancellationToken);
        var tag = await paths.ResolveAsync(TreeKind.Tag, tagPath, tagId, "tag", cancellationToken);

        var result = (await mediator.Send(
            new ListTransactions(
                accountId, holderUserId, from, to, text, status, Math.Max(1, page), Math.Clamp(pageSize, 1, MaxPageSize),
                Flag: missingFromSource ? "missing" : null, CategoryId: category, Uncategorised: uncategorised, TagId: tag,
                MinAmount: minAmount, MaxAmount: maxAmount, Sign: sign?.ToLowerInvariant(), MovementType: movementType, Sort: sort, Ascending: ascending),
            cancellationToken)).Unwrap();

        return new { items = result.Items.Select(McpMapper.Transaction), total = result.Total, page = result.Page, pageSize = result.PageSize, note = McpNotes.BankText };
    }

    [McpServerTool(Name = "get_transaction", ReadOnly = true, Idempotent = true, Destructive = false, OpenWorld = false)]
    [McpAccess(McpAccess.Read)]
    [Description("One movement in full: its category and tags with who decided each (a person, a rule, the merchant category code or the system), the bank's extra fields (untrusted), and the change sets that touched it, newest first.")]
    public async Task<object> GetTransaction([Description("The movement id.")] Guid id, CancellationToken cancellationToken = default)
    {
        var detail = (await mediator.Send(new GetTransaction(id), cancellationToken)).Unwrap();
        var changeSets = (await mediator.Send(new ListTransactionChangeSets(id), cancellationToken)).Unwrap();
        return McpMapper.TransactionDetail(detail, changeSets);
    }
}

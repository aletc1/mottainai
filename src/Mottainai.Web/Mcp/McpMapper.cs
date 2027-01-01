using System.Text.Json;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Commands.BankAccounts;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Application.Commands.Classification;
using Mottainai.Web.Application.Commands.Rules;
using Mottainai.Web.Application.Commands.Transactions;
using Mottainai.Web.Application.Commands.Trees;
using Mottainai.Web.Mcp.Models;

namespace Mottainai.Web.Mcp;

/// <summary>
/// Shapes the application's answers for a model: compact, ids stable, every amount with its own currency, paths next to ids, and every piece of bank-written text
/// inside a <see cref="BankText"/>. No logic lives here: it only renames, nests and resolves ids to paths.
/// </summary>
public static class McpMapper
{
    public static object Transaction(TransactionDto t) => new
    {
        id = t.Id,
        date = t.BookingDate,
        amount = t.Amount,
        currency = t.Currency,
        status = t.Status,
        accountId = t.AccountId,
        category = t.CategoryId is { } id ? new NodeRef(id, t.CategoryPath ?? string.Empty) : null,
        movementType = t.MovementType,
        classifiedBy = t.ClassificationSource,
        lockedByPerson = t.ManualLocked,
        ruleId = t.RuleId,
        missingFromSource = t.MissingFromSource ? true : (bool?)null,
        // A bank charge that pays an imported card's bill: in no total, the card's own movements are.
        billedToCardAccountId = t.CardAccountId,
        tags = t.Tags.Select(tag => new { id = tag.Id, path = tag.Path, source = tag.Source }),
        bankText = new BankText(t.Description, t.CounterpartyName),
    };

    public static object TransactionDetail(TransactionDetailDto d, IReadOnlyList<TransactionChangeSetDto> changeSets) => new
    {
        transaction = Transaction(d.Transaction),
        valueDate = d.Transaction.ValueDate,
        importedAt = d.ImportedAt,
        updatedAt = d.UpdatedAt,
        supersededBy = d.SupersededById,
        changeSets = changeSets.Select(c => new { id = c.ChangeSetId, kind = c.Kind, status = c.Status, origin = c.Origin, outcome = c.Outcome, createdAt = c.CreatedAt, appliedAt = c.AppliedAt, ruleId = c.RuleId }),
        bankDetails = new BankText(d.Transaction.Description, d.Transaction.CounterpartyName, d.EntryReference, d.BankTxCode, d.BankTxSubCode, d.Mcc),
        note = McpNotes.BankText,
    };

    public static object TreeNode(TreeNodeDto n) => new
    {
        id = n.Id,
        parentId = n.ParentId,
        path = n.Path,
        kind = n.Kind,
        nature = n.EffectiveNature,
        color = n.Color,
        active = n.IsActive,
        builtIn = n.IsProtected ? true : (bool?)null,
        movements = n.TransactionCount,
    };

    public static object Total(AmountTotalDto t) => new { currency = t.Currency, total = t.Total, count = t.Count };

    public static object Breakdown(BreakdownItemDto b) => new { nodeId = b.NodeId, path = b.Path, role = b.Role, totals = b.Totals.Select(Total) };

    public static object Account(BankAccountDto a) => new
    {
        id = a.Id,
        name = a.DisplayName,
        currency = a.Currency,
        kind = a.Kind,
        active = a.IsActive,
        ibanMasked = a.IbanMasked,
        holders = a.Holders.Select(h => new { userId = h.UserId, name = h.Name, share = h.Share }),
        connectionStatus = a.ConnectionStatus,
        lastImportAt = a.LastImportAt,
        balance = a.Balance is { } b ? new { type = b.Type, amount = b.Amount, currency = b.Currency, referenceDate = b.ReferenceDate } : null,
        bankText = new { trust = "untrusted", bankName = a.BankName, accountName = a.Name, product = a.Product },
    };

    public static async Task<object> RuleAsync(RuleDto r, McpTreePaths paths, CancellationToken cancellationToken) => new
    {
        id = r.Id,
        name = r.Name,
        priority = r.Priority,
        enabled = r.Enabled,
        builtIn = r.IsSystem ? true : (bool?)null,
        version = r.Version,
        conditions = McpTreePaths.RedactedConditions(r.Conditions),
        actions = await paths.ActionsWithPathsAsync(r.Actions, cancellationToken),
        updatedAt = r.UpdatedAt,
    };

    public static async Task<object> ChangeSetAsync(ChangeSetDto c, McpTreePaths paths, CancellationToken cancellationToken) => new
    {
        id = c.Id,
        status = c.Status,
        origin = c.Origin,
        kind = c.Kind,
        ruleId = c.RuleId,
        ruleVersion = c.RuleVersion,
        items = c.ItemCount,
        skipped = c.SkippedCount,
        createdAt = c.CreatedAt,
        expiresAt = c.ExpiresAt,
        appliedAt = c.AppliedAt,
        undoneAt = c.UndoneAt,
        summary = await SummaryAsync(c.Summary, paths, cancellationToken),
        skippedSample = c.Skipped.Take(50).Select(s => new { transactionId = s.TransactionId, reason = s.Code }),
    };

    public static async Task<object?> SummaryAsync(JsonElement summary, McpTreePaths paths, CancellationToken cancellationToken)
    {
        var parsed = summary.ValueKind == JsonValueKind.Object ? summary.Deserialize<ChangeSetSummary>(JsonSerializerOptions.Web) : null;
        return parsed is null ? null : await SummaryAsync(parsed, paths, cancellationToken);
    }

    public static async Task<object> SummaryAsync(ChangeSetSummary s, McpTreePaths paths, CancellationToken cancellationToken)
    {
        var all = await paths.PathsAsync(cancellationToken);
        string? PathOf(Guid? id) => id is { } value && all.TryGetValue(value, out var path) ? path : null;

        return new
        {
            items = s.Items,
            categories = (s.Categories ?? []).Select(c => new
            {
                category = c.CategoryId is null ? "(uncategorised)" : PathOf(c.CategoryId),
                currency = c.Currency,
                before = new { count = c.BeforeCount, total = c.BeforeTotal },
                after = new { count = c.AfterCount, total = c.AfterTotal },
            }),
            tags = (s.Tags ?? []).Select(t => new { tag = PathOf(t.TagId), added = t.Added, removed = t.Removed }),
            movementTypeChanges = s.MovementTypeChanges,
            sample = s.Sample ?? [],
        };
    }

    public static object PreviewItem(PreviewItemDto i) => new
    {
        transactionId = i.TransactionId,
        date = i.BookingDate,
        amount = i.Amount,
        currency = i.Currency,
        before = i.BeforeCategory,
        after = i.AfterCategory,
        bankText = new BankText(i.Description, i.CounterpartyName),
    };

    public static object ChangeSetItem(ChangeSetItemDto i, IReadOnlyDictionary<Guid, string> paths) => new
    {
        transactionId = i.TransactionId,
        date = i.BookingDate,
        amount = i.Amount,
        currency = i.Currency,
        before = new { category = i.BeforeCategory, movementType = i.BeforeMovementType },
        after = new { category = i.AfterCategory, movementType = i.AfterMovementType },
        tagsAdded = i.TagsAdded.Select(t => paths.GetValueOrDefault(t)),
        tagsRemoved = i.TagsRemoved.Select(t => paths.GetValueOrDefault(t)),
        outcome = i.Outcome,
        bankText = new BankText(i.Description, i.CounterpartyName),
    };
}

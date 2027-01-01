using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Import;
using Mottainai.Web.Application.Banking.Sync;
using Mottainai.Web.Application.Cards;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Categories;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.Web.Application.Commands.Cards;

public sealed class ImportCardStatementHandler(
    IAppDbContext db, ICardStatementReader reader, CardChargeLinker linker, IPostSyncPipeline postSync, IServiceScopeFactory scopes, TenantToday tenantToday, ICurrentUser current,
    TimeProvider clock)
    : IRequestHandler<ImportCardStatement, ValueTask<Result<CardImportDto>>>
{
    private const int MaxRows = 5000;
    private const int MaxDescription = 2000;

    /// <summary>A bill is charged at the latest about this long after the first purchase it pays.</summary>
    private const int FirstBillDays = 25;

    public async ValueTask<Result<CardImportDto>> Handle(ImportCardStatement request, CancellationToken cancellationToken)
    {
        var card = await db.BankAccounts.SingleOrDefaultAsync(a => a.Id == request.CardId && a.BankConnectionId == null, cancellationToken);
        if (card is null)
        {
            return Result.Fail<CardImportDto>(ErrorKind.NotFound, "card-account-not-found");
        }

        if (reader.Read(request.Content, MaxRows) is not { } sheet)
        {
            return Result.Fail<CardImportDto>(ErrorKind.Invalid, "unknown-card-file");
        }

        var parsed = CaixaBankStatementParser.Parse(sheet);
        if (!parsed.IsSuccess)
        {
            return Result.Fail<CardImportDto>(parsed.Kind, parsed.Code!);
        }

        var rows = parsed.Value!;
        var first = rows.Min(r => r.Date);
        var charges = await CardReconciliation.ChargesAsync(db, card, cancellationToken);
        var (suggestedFrom, suggestedIgnored) = Suggest(charges, rows, await tenantToday.GetAsync(cancellationToken));
        var ignoredFrom = request.ChargesIgnoredFrom ?? card.ChargesIgnoredFrom ?? suggestedIgnored;
        var purchasesFrom = request.PurchasesFrom ?? card.PurchasesFrom ?? (suggestedFrom <= ignoredFrom ? suggestedFrom : ignoredFrom);
        if (purchasesFrom > ignoredFrom)
        {
            return Result.Fail<CardImportDto>(ErrorKind.Invalid, "invalid-card-dates");
        }

        var kept = rows.Where(r => r.Date >= purchasesFrom).ToList();
        var stored = await db.Transactions.Where(t => t.BankAccountId == card.Id).AsNoTracking().ToListAsync(cancellationToken);

        // The same counting as a bank's answer (ADR 0001): of k identical rows in the file and m stored, k - m are new. No pending and no missing detection: a file is not a window of the bank.
        var now = clock.GetUtcNow();
        var plan = TransactionUpsert.Plan(card.Id, [.. kept.Select(r => ToNormalized(r, card.Currency))], stored, new ReconcileSettings(now, PendingFrom: null));

        var purchases = stored.Concat(plan.Insert).Select(t => new CardPurchase(t.BookingDate, t.Amount.Amount)).ToList();
        var checks = BillingCycleMatcher.Match(charges, purchases);
        var result = new CardImportDto(
            rows.Count,
            plan.Insert.Count,
            kept.Count - plan.Insert.Count,
            rows.Count - kept.Count,
            first,
            rows.Max(r => r.Date),
            -rows.Where(r => r.Amount < 0).Sum(r => r.Amount),
            rows.Where(r => r.Amount > 0).Sum(r => r.Amount),
            purchasesFrom,
            ignoredFrom,
            charges.Count > 0,
            checks.Count == 0 || checks.Any(c => c.Status == CycleStatus.Matched),
            [.. checks.Where(c => c.Date >= ignoredFrom).Reverse().Select(CardRules.ToDto)],
            request.Save);
        if (!request.Save)
        {
            return Result.Ok(result);
        }

        card.PurchasesFrom = purchasesFrom;
        card.ChargesIgnoredFrom = ignoredFrom;
        foreach (var row in plan.Insert)
        {
            row.Source = TransactionSource.FileImport;

            // A credit on a card gives money back: it is never income.
            row.MovementType = row.Amount.Amount > 0 ? MovementType.Refund : MovementType.Unknown;
        }

        db.Transactions.AddRange(plan.Insert);
        db.AuditLog.Add(AuditEntries.Create(current.UserId, "bank_card.imported", now, nameof(BankAccount), card.Id.ToString(), new { rows = rows.Count, added = plan.Insert.Count }));
        await db.SaveChangesAsync(cancellationToken);

        await linker.LinkAsync(card.SettlementAccountId, cancellationToken);
        // Everything of the card nobody has classified, not only what this file added: an import that failed half-way is healed by the next.
        var open = await db.Transactions.Where(t => t.BankAccountId == card.Id && t.ClassificationSource == null).Select(t => t.Id).ToListAsync(cancellationToken);
        await postSync.RunAsync(card.Id, open, syncRunId: null, cancellationToken);
        await SettleRefundsAsync(card.Id, cancellationToken);

        return Result.Ok(result);
    }

    /// <summary>
    /// From when the bills stop counting, and from when purchases are taken: the first bill the file explains and the first purchase of its cycle. With none explained, the first bill late enough to
    /// be paying the file's first purchase, or today when there is none yet.
    /// </summary>
    private static (DateOnly PurchasesFrom, DateOnly ChargesIgnoredFrom) Suggest(IReadOnlyList<CardCharge> charges, IReadOnlyList<CardStatementRow> rows, DateOnly today)
    {
        var first = rows.Min(r => r.Date);
        var explained = BillingCycleMatcher.Match(charges, rows.Select(r => new CardPurchase(r.Date, r.Amount))).FirstOrDefault(c => c.Status == CycleStatus.Matched);
        if (explained is { From: { } from })
        {
            return (from, explained.Date);
        }

        var next = charges.Select(c => c.Date).Where(d => d >= first.AddDays(FirstBillDays)).Order().Cast<DateOnly?>().FirstOrDefault();

        return (first, next ?? today);
    }

    /// <summary>Free text can carry an IBAN: masked before anything is hashed or stored, on every import, so the same row always hashes alike.</summary>
    private static string Mask(string concept)
    {
        var text = RawPayloadSanitizer.MaskIbansInText(concept);

        return text.Length > MaxDescription ? text[..MaxDescription] : text;
    }

    private static NormalizedTransaction ToNormalized(CardStatementRow row, Currency currency) =>
        new(
            RawJson: "{}",
            ProviderStatus: "BOOK",
            Status: TransactionStatus.Booked,
            Amount: new Money(row.Amount, currency),
            BookingDate: row.Date,
            BookingDateSource: BookingDateSource.Booking,
            ValueDate: null,
            TransactionDate: row.Date,
            CounterpartyName: null,
            CounterpartyIbanMasked: null,
            CounterpartyIbanHash: null,
            Description: Mask(row.Concept),
            Mcc: null,
            BankTxCode: null,
            BankTxSubCode: null,
            BankTxDescription: null,
            EntryReference: null,
            TransactionId: null);

    /// <summary>
    /// A credit on a card gives money back: it is a refund, never income. The post-sync steps type by the sign, so this runs after them, on a context of its own (this one still holds the rows as
    /// they were inserted). One no rule gave a category goes to the refunds node, which any rule or person can still replace. What a person locked is left alone.
    /// </summary>
    private async Task SettleRefundsAsync(Guid cardId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var fresh = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var refunds = await fresh.Categories.Where(c => c.Key == ProtectedCategories.Refunds).Select(c => (Guid?)c.Id).FirstOrDefaultAsync(cancellationToken);
        var credits = await fresh.Transactions
            .Where(t => t.BankAccountId == cardId && t.Amount.Amount > 0 && !t.ManualLocked && (t.CategoryId == null || t.MovementType == MovementType.Income))
            .ToListAsync(cancellationToken);
        foreach (var row in credits)
        {
            row.MovementType = MovementType.Refund;
            if (row.CategoryId is null && refunds is not null)
            {
                row.CategoryId = refunds;
                row.ClassificationSource = ClassificationSource.System;
            }
        }

        await fresh.SaveChangesAsync(cancellationToken);
    }
}

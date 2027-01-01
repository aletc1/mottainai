using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Cards;

/// <summary>Reads what the matcher needs of one card: the charges of its bill and its own movements.</summary>
public static class CardReconciliation
{
    /// <summary>Every booked charge of the card's bill on its settlement account, whatever its date.</summary>
    public static async Task<List<CardCharge>> ChargesAsync(IAppDbContext db, BankAccount card, CancellationToken cancellationToken)
    {
        if (card.SettlementAccountId is not { } account)
        {
            return [];
        }

        // Only what recognises a bill is read: never the bank's raw payload.
        var debits = await db.Transactions
            .Where(t => t.BankAccountId == account && t.Status == TransactionStatus.Booked && t.Amount.Amount < 0)
            .Select(t => new { t.BookingDate, t.Amount.Amount, t.Description, t.CounterpartyName })
            .ToListAsync(cancellationToken);

        return [.. debits.Where(t => CardChargeLinker.IsBill(card.SettlementText, t.Amount, t.Description, t.CounterpartyName)).Select(t => new CardCharge(t.BookingDate, -t.Amount))];
    }

    /// <summary>The booked charges already linked to the card: what the attention check needs, without reading the whole settlement account on every page.</summary>
    public static async Task<List<CardCharge>> LinkedChargesAsync(IAppDbContext db, Guid cardId, CancellationToken cancellationToken) =>
        (await db.Transactions
            .Where(t => t.CardAccountId == cardId && t.Status == TransactionStatus.Booked)
            .Select(t => new { t.BookingDate, t.Amount.Amount })
            .ToListAsync(cancellationToken))
        .Select(t => new CardCharge(t.BookingDate, -t.Amount))
        .ToList();

    public static async Task<List<CardPurchase>> PurchasesAsync(IAppDbContext db, Guid cardId, CancellationToken cancellationToken) =>
        (await db.Transactions
            .Where(t => t.BankAccountId == cardId && t.Status == TransactionStatus.Booked)
            .Select(t => new { t.BookingDate, t.Amount.Amount })
            .ToListAsync(cancellationToken))
        .Select(t => new CardPurchase(t.BookingDate, t.Amount))
        .ToList();

    /// <summary>The bills the card has stopped counting, each with what explains it.</summary>
    public static IReadOnlyList<CycleCheck> Ignored(BankAccount card, IEnumerable<CardCharge> charges, IEnumerable<CardPurchase> purchases) =>
        card.ChargesIgnoredFrom is { } from ? [.. BillingCycleMatcher.Match(charges, purchases).Where(c => c.Date >= from)] : [];
}

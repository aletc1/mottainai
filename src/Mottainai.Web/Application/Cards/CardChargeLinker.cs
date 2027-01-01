using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Cards;

/// <summary>
/// Marks the bank charges that pay an imported card's bill (docs/credit-cards.md): the debits of the settlement account that carry the card's text, dated from <c>ChargesIgnoredFrom</c> on.
/// Only the link changes, never the category, so no rule or manual choice is touched. It leaves the links exactly as the cards say, so running it again changes nothing.
/// </summary>
public sealed class CardChargeLinker(IAppDbContext db)
{
    /// <summary>The links of one settlement account, or of every one of the family's when <paramref name="settlementAccountId"/> is null. Saves what changed.</summary>
    public async Task<int> LinkAsync(Guid? settlementAccountId, CancellationToken cancellationToken)
    {
        var cards = await db.BankAccounts
            .Where(a => a.BankConnectionId == null && a.SettlementAccountId != null && (settlementAccountId == null || a.SettlementAccountId == settlementAccountId))
            .OrderBy(a => a.CreatedAt)
            .ToListAsync(cancellationToken);
        var changed = 0;
        foreach (var account in cards.Select(c => c.SettlementAccountId!.Value).Distinct())
        {
            var mine = cards.Where(c => c.SettlementAccountId == account).ToList();
            var ids = mine.Select(c => (Guid?)c.Id).ToList();
            var earliest = mine.Min(c => c.ChargesIgnoredFrom);
            var rows = await db.Transactions
                .Where(t => t.BankAccountId == account && (ids.Contains(t.CardAccountId) || (t.Amount.Amount < 0 && earliest != null && t.BookingDate >= earliest)))
                .ToListAsync(cancellationToken);
            foreach (var row in rows)
            {
                var card = mine.FirstOrDefault(c => Pays(c, row))?.Id;
                if (row.CardAccountId != card)
                {
                    row.CardAccountId = card;
                    changed++;
                }
            }
        }

        if (changed > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return changed;
    }

    /// <summary>Whether the movement is a charge of the card's bill: the card's text, ignoring case and accents, on a debit dated from the card's start.</summary>
    public static bool Pays(BankAccount card, Transaction row) =>
        card.ChargesIgnoredFrom is { } from && row.BookingDate >= from && IsBill(card.SettlementText, row.Amount.Amount, row.Description, row.CounterpartyName)
        && row.Status is TransactionStatus.Booked or TransactionStatus.Pending;

    /// <summary>A debit that carries the text, whatever its date.</summary>
    public static bool IsBill(string? settlementText, decimal amount, string? description, string? counterparty)
    {
        var text = TextNormalizer.Normalize(settlementText?.Trim());

        return text.Length > 0 && amount < 0
            && (TextNormalizer.Normalize(description).Contains(text, StringComparison.Ordinal)
                || TextNormalizer.Normalize(counterparty).Contains(text, StringComparison.Ordinal));
    }
}

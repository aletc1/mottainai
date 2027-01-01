using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// The movements the totals count, as one query: booked (or pending, for the separate subtotal), in the period, of the account or holder asked for, without internal transfers (unless asked
/// to keep them) and never the charges of an imported card's bill. With the joint flag, only the accounts that have more than one holder (their full amounts). With a holder, each amount is multiplied by that person's share of the account, so a joint account is never counted twice across the family and a person sees their part.
/// </summary>
public static class TotalsQuery
{
    public static IQueryable<AmountRow> Rows(IAppDbContext db, TransactionStatus status, DateOnly? from, DateOnly? to, Guid? accountId, Guid? holderUserId, bool keepTransfers) =>
        Rows(db, status, from, to, accountId, holderUserId, keepTransfers, jointOnly: false);

    public static IQueryable<AmountRow> Rows(IAppDbContext db, TransactionStatus status, DateOnly? from, DateOnly? to, Guid? accountId, Guid? holderUserId, bool keepTransfers, bool jointOnly)
    {
        // A bank charge that pays an imported card's bill is in no total, transfers kept or not: the card's purchases are (docs/credit-cards.md).
        var query = db.Transactions.Where(t => t.Status == status && t.CardAccountId == null);
        if (from is { } start)
        {
            query = query.Where(t => t.BookingDate >= start);
        }

        if (to is { } end)
        {
            query = query.Where(t => t.BookingDate <= end);
        }

        if (accountId is { } account)
        {
            query = query.Where(t => t.BankAccountId == account);
        }

        if (jointOnly)
        {
            // Accounts with more than one holder, in full: a subset of the family's money, not somebody's share of it.
            var joint = db.BankAccountHolders.GroupBy(h => h.BankAccountId).Where(g => g.Count() > 1).Select(g => g.Key);
            query = query.Where(t => joint.Contains(t.BankAccountId));
        }

        if (!keepTransfers)
        {
            query = query.Where(t => t.MovementType != MovementType.InternalTransfer);
        }

        if (holderUserId is { } holder)
        {
            return query.Join(
                db.BankAccountHolders.Where(h => h.UserId == holder),
                t => t.BankAccountId,
                h => h.BankAccountId,
                (t, h) => new AmountRow { Id = t.Id, CategoryId = t.CategoryId, BookingDate = t.BookingDate, MovementType = t.MovementType, Amount = t.Amount.Amount * h.Share, Currency = t.Amount.Currency });
        }

        return query.Select(t => new AmountRow { Id = t.Id, CategoryId = t.CategoryId, BookingDate = t.BookingDate, MovementType = t.MovementType, Amount = t.Amount.Amount, Currency = t.Amount.Currency });
    }

    /// <summary>The rows that carry at least one of the tags, each once however many of them it has.</summary>
    public static IQueryable<AmountRow> Tagged(IAppDbContext db, IQueryable<AmountRow> rows, IReadOnlySet<Guid> tagIds) =>
        rows.Where(r => db.TransactionTags.Any(tt => tt.TransactionId == r.Id && tagIds.Contains(tt.TagId)));
}

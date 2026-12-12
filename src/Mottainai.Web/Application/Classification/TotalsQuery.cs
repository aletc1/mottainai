using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>
/// The movements the totals count, as one query: booked (or pending, for the separate subtotal), in the period, of the account or holder asked for, without internal transfers (unless asked
/// to keep them). With a holder, each amount is multiplied by that person's share of the account, so a joint account is never counted twice across the family and a person sees their part.
/// </summary>
public static class TotalsQuery
{
    public static IQueryable<AmountRow> Rows(IAppDbContext db, TransactionStatus status, DateOnly? from, DateOnly? to, Guid? accountId, Guid? holderUserId, bool keepTransfers)
    {
        var query = db.Transactions.Where(t => t.Status == status);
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
                (t, h) => new AmountRow { Id = t.Id, CategoryId = t.CategoryId, BookingDate = t.BookingDate, Amount = t.Amount.Amount * h.Share, Currency = t.Amount.Currency });
        }

        return query.Select(t => new AmountRow { Id = t.Id, CategoryId = t.CategoryId, BookingDate = t.BookingDate, Amount = t.Amount.Amount, Currency = t.Amount.Currency });
    }

    /// <summary>The rows that carry at least one of the tags, each once however many of them it has.</summary>
    public static IQueryable<AmountRow> Tagged(IAppDbContext db, IQueryable<AmountRow> rows, IReadOnlySet<Guid> tagIds) =>
        rows.Where(r => db.TransactionTags.Any(tt => tt.TransactionId == r.Id && tagIds.Contains(tt.TagId)));
}

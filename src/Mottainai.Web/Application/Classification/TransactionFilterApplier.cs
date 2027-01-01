using Mottainai.Web.Application.Dashboard;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Classification;

/// <summary>Turns a <see cref="TransactionFilter"/> into a query. Core EF only: Application never sees a provider function.</summary>
public static class TransactionFilterApplier
{
    public const int MaxTextLength = 100;

    /// <summary>Resolves the category and tag nodes of the filter against the family's trees. A node that is not the family's gives the code <c>node-not-found</c>.</summary>
    public static async Task<(ResolvedFilter? Resolved, string? Error)> ResolveAsync(IAppDbContext db, TransactionFilter filter, CancellationToken cancellationToken)
    {
        if ((filter.Text?.Trim().Length ?? 0) > MaxTextLength || (filter.From is { } from && filter.To is { } to && from > to) || (filter.MinAmount > filter.MaxAmount)
            || (filter.Sign is not (null or "debit" or "credit")) || (filter.CategoryId is not null && filter.Uncategorised)
            || (filter.JointOnly && filter.HolderUserId is not null))
        {
            return (null, "invalid-filter");
        }

        IReadOnlySet<Guid>? categoryIds = null;
        IReadOnlySet<Guid>? uncategorised = null;
        if (filter.CategoryId is not null || filter.Uncategorised)
        {
            var categories = await TreeStore.LoadAsync(db, TreeKind.Category, cancellationToken);
            if (filter.CategoryId is { } categoryId)
            {
                if (categories.Find(categoryId) is null)
                {
                    return (null, "node-not-found");
                }

                categoryIds = categories.SubtreeIds(categoryId);
            }
            else
            {
                // "Uncategorised" is no category, or the family's "Sin categorizar" node and what hangs from it.
                uncategorised = categories.Nodes.OfType<Category>().Where(c => c.Key == Domain.Categories.ProtectedCategories.Uncategorised).SelectMany(c => categories.SubtreeIds(c.Id)).ToHashSet();
            }
        }

        HashSet<Guid>? natureIds = null;
        IReadOnlySet<Guid>? natureUncategorised = null;
        if (filter.Nature is { } nature)
        {
            // The same reading of the tree as the dashboard's split (CashflowTree), so a part of it and the movements behind it agree.
            var cashflow = new CashflowTree(await TreeStore.LoadAsync(db, TreeKind.Category, cancellationToken));
            natureIds = cashflow.Tree.Nodes.OfType<Category>().Where(c => nature.Matches(cashflow.Of(c.Id))).Select(c => c.Id).ToHashSet();
            if (nature == NatureFilter.Unassigned)
            {
                natureUncategorised = cashflow.UncategorisedRootId is { } root ? cashflow.Tree.SubtreeIds(root).ToHashSet() : new HashSet<Guid>();

                // The uncategorised node counts debits only (as NatureSpending does): its credits are not spending, so it must not match by id.
                natureIds.ExceptWith(natureUncategorised);
            }
        }

        IReadOnlySet<Guid>? tagIds = null;
        if (filter.TagId is { } tagId)
        {
            var tags = await TreeStore.LoadAsync(db, TreeKind.Tag, cancellationToken);
            if (tags.Find(tagId) is null)
            {
                return (null, "node-not-found");
            }

            tagIds = tags.SubtreeIds(tagId);
        }

        return (new ResolvedFilter(filter, categoryIds, tagIds, uncategorised, natureIds, natureUncategorised), null);
    }

    public static IQueryable<Transaction> Apply(IAppDbContext db, IQueryable<Transaction> query, ResolvedFilter resolved)
    {
        var f = resolved.Filter;
        if (f.AccountId is { } accountId)
        {
            query = query.Where(t => t.BankAccountId == accountId);
        }

        if (f.HolderUserId is { } holderId)
        {
            var held = db.BankAccountHolders.Where(h => h.UserId == holderId).Select(h => h.BankAccountId);
            query = query.Where(t => held.Contains(t.BankAccountId));
        }

        if (f.JointOnly)
        {
            var joint = db.BankAccountHolders.GroupBy(h => h.BankAccountId).Where(g => g.Count() > 1).Select(g => g.Key);
            query = query.Where(t => joint.Contains(t.BankAccountId));
        }

        if (f.From is { } from)
        {
            query = query.Where(t => t.BookingDate >= from);
        }

        if (f.To is { } to)
        {
            query = query.Where(t => t.BookingDate <= to);
        }

        query = f.Status is { } status
            ? query.Where(t => t.Status == status)
            : query.Where(t => t.Status == TransactionStatus.Booked || t.Status == TransactionStatus.Pending);

        if (f.MissingFromSource)
        {
            query = query.Where(t => t.MissingFromSourceAt != null && t.Status == TransactionStatus.Booked);
        }

        if (resolved.CategoryIds is { } categoryIds)
        {
            query = query.Where(t => t.CategoryId != null && categoryIds.Contains(t.CategoryId.Value));
        }
        else if (f.Uncategorised)
        {
            var uncategorised = resolved.UncategorisedIds ?? new HashSet<Guid>();
            query = query.Where(t => t.CategoryId == null || uncategorised.Contains(t.CategoryId.Value));
        }

        if (resolved.NatureIds is { } natureIds)
        {
            // Transfers between the family's own accounts are not spending, whatever their category (the split's TotalsQuery leaves them out too).
            query = query.Where(t => t.MovementType != MovementType.InternalTransfer && t.CardAccountId == null);
            if (resolved.NatureUncategorisedIds is { } natureUncategorised)
            {
                // The unassigned part: categories with no nature, and the uncategorised debits.
                query = query.Where(t =>
                    (t.CategoryId != null && natureIds.Contains(t.CategoryId.Value))
                    || (t.Amount.Amount < 0 && (t.CategoryId == null || natureUncategorised.Contains(t.CategoryId.Value))));
            }
            else
            {
                query = query.Where(t => t.CategoryId != null && natureIds.Contains(t.CategoryId.Value));
            }
        }

        if (resolved.TagIds is { } tagIds)
        {
            query = query.Where(t => db.TransactionTags.Any(tt => tt.TransactionId == t.Id && tagIds.Contains(tt.TagId)));
        }

        if (f.MinAmount is { } min)
        {
            query = query.Where(t => t.Amount.Amount >= min);
        }

        if (f.MaxAmount is { } max)
        {
            query = query.Where(t => t.Amount.Amount <= max);
        }

        if (f.Sign == "debit")
        {
            query = query.Where(t => t.Amount.Amount < 0);
        }
        else if (f.Sign == "credit")
        {
            query = query.Where(t => t.Amount.Amount > 0);
        }

        if (f.MovementType is { } movement)
        {
            query = query.Where(t => t.MovementType == movement);
        }

        var text = f.Text?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(text))
        {
            // Core EF only (the dependency rule keeps provider functions out of this layer). EF translates ToLower() to the database's lower() but not ToLowerInvariant() or the
            // StringComparison overloads that CA1304, CA1311 and CA1862 ask for, so those three are off here: the column is lower-cased by the database, the term by us.
#pragma warning disable CA1304, CA1311, CA1862
            query = query.Where(t => (t.Description != null && t.Description.ToLower().Contains(text)) || (t.CounterpartyName != null && t.CounterpartyName.ToLower().Contains(text)));
#pragma warning restore CA1304, CA1311, CA1862
        }

        return query;
    }
}

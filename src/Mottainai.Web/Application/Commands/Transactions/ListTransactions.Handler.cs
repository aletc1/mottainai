using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Dashboard;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Transactions;

public sealed class ListTransactionsHandler(IAppDbContext db) : IRequestHandler<ListTransactions, ValueTask<Result<TransactionPageDto>>>
{
    public const int MaxPageSize = 200;

    public async ValueTask<Result<TransactionPageDto>> Handle(ListTransactions request, CancellationToken cancellationToken)
    {
        TransactionStatus? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!Enum.TryParse<TransactionStatus>(request.Status, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
            {
                return Result.Fail<TransactionPageDto>(ErrorKind.Invalid, "invalid-status");
            }

            status = parsed;
        }

        MovementType? movement = null;
        if (!string.IsNullOrWhiteSpace(request.MovementType))
        {
            if (!Enum.TryParse<MovementType>(request.MovementType, ignoreCase: true, out var parsedType) || !Enum.IsDefined(parsedType))
            {
                return Result.Fail<TransactionPageDto>(ErrorKind.Invalid, "invalid-movement-type");
            }

            movement = parsedType;
        }

        var missing = false;
        if (!string.IsNullOrWhiteSpace(request.Flag))
        {
            if (!string.Equals(request.Flag, "missing", StringComparison.OrdinalIgnoreCase))
            {
                return Result.Fail<TransactionPageDto>(ErrorKind.Invalid, "invalid-flag");
            }

            missing = true;
        }

        var byAmount = string.Equals(request.Sort, "amount", StringComparison.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(request.Sort) && !byAmount && !string.Equals(request.Sort, "date", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Fail<TransactionPageDto>(ErrorKind.Invalid, "invalid-sort");
        }

        if (!NatureFilters.TryParse(request.Nature, out var nature))
        {
            return Result.Fail<TransactionPageDto>(ErrorKind.Invalid, "invalid-filter");
        }

        var filter = new TransactionFilter(request.Search, request.From, request.To, request.AccountId, request.HolderUserId, request.CategoryId, request.Uncategorised, request.TagId,
            request.MinAmount, request.MaxAmount, request.Sign?.ToLowerInvariant(), movement, status, missing) { JointOnly = request.Joint, Nature = nature };
        var (resolved, error) = await TransactionFilterApplier.ResolveAsync(db, filter, cancellationToken);
        if (resolved is null)
        {
            return Result.Fail<TransactionPageDto>(error == "node-not-found" ? ErrorKind.NotFound : ErrorKind.Invalid, error!);
        }

        var page = Math.Clamp(request.Page, 1, 1_000_000); // keeps (page - 1) * pageSize inside an int
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);

        // The tenant filter already limits everything to this family; an account or holder of another family simply matches nothing.
        var query = TransactionFilterApplier.Apply(db, db.Transactions.AsQueryable(), resolved);
        var total = await query.CountAsync(cancellationToken);

        IOrderedQueryable<Transaction> ordered = (byAmount, request.Ascending) switch
        {
            (true, true) => query.OrderBy(t => t.Amount.Amount),
            (true, false) => query.OrderByDescending(t => t.Amount.Amount),
            (false, true) => query.OrderBy(t => t.BookingDate).ThenBy(t => t.CreatedAt),
            _ => query.OrderByDescending(t => t.BookingDate).ThenByDescending(t => t.CreatedAt),
        };
        var rows = await ordered.ThenBy(t => t.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);

        var accountIds = rows.Select(r => r.BankAccountId).Concat(rows.Select(r => r.CardAccountId).OfType<Guid>()).Distinct().ToList();
        var names = (await db.BankAccounts.Where(a => accountIds.Contains(a.Id)).ToListAsync(cancellationToken)).ToDictionary(a => a.Id, AccountName);

        var categories = await TreeStore.LoadAsync(db, TreeKind.Category, cancellationToken);
        var tags = await TreeStore.LoadAsync(db, TreeKind.Tag, cancellationToken);
        var rowIds = rows.Select(r => r.Id).ToList();
        var tagRows = (await db.TransactionTags.Where(tt => rowIds.Contains(tt.TransactionId)).ToListAsync(cancellationToken)).ToLookup(tt => tt.TransactionId);

        var items = rows.Select(r => ToDto(r, names.GetValueOrDefault(r.BankAccountId) ?? "", categories, tags, tagRows[r.Id], r.CardAccountId is { } card ? names.GetValueOrDefault(card) : null)).ToList();

        return Result.Ok(new TransactionPageDto(items, total, page, pageSize));
    }

    public static string AccountName(BankAccount account) => account.DisplayName ?? account.Name ?? account.Product ?? account.IbanMasked?.Value ?? "";

    public static TransactionDto ToDto(Transaction t, string accountName, TreeIndex categories, TreeIndex tags, IEnumerable<TransactionTag> tagRows, string? cardName = null) =>
        new(t.Id, t.BankAccountId, accountName, t.BookingDate, t.ValueDate, t.Amount.Amount, t.Amount.Currency.Code, t.Status.ToString(), t.CounterpartyName, t.Description, t.MissingFromSourceAt != null,
            t.CategoryId, t.CategoryId is { } category && categories.Find(category) is not null ? categories.DisplayPath(category) : null, t.MovementType.ToString(), t.ClassificationSource?.ToString(),
            t.ManualLocked, t.RuleId,
            [.. tagRows.Where(tt => tags.Find(tt.TagId) is not null).Select(tt => new TransactionTagDto(tt.TagId, tags.DisplayPath(tt.TagId), tt.Source.ToString())).OrderBy(x => x.Path, StringComparer.Ordinal)], t.CardAccountId, cardName);
}

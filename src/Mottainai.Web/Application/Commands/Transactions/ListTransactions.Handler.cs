using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Transactions;

public sealed class ListTransactionsHandler(IAppDbContext db) : IRequestHandler<ListTransactions, ValueTask<Result<TransactionPageDto>>>
{
    public const int MaxPageSize = 200;
    public const int MaxSearchLength = 100;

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

        var search = request.Search?.Trim().ToLowerInvariant();
        if (search is { Length: > MaxSearchLength } || (request.From is { } from && request.To is { } to && from > to))
        {
            return Result.Fail<TransactionPageDto>(ErrorKind.Invalid, "invalid-filter");
        }

        var page = Math.Clamp(request.Page, 1, 1_000_000); // keeps (page - 1) * pageSize inside an int
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);

        // The tenant filter already limits everything to this family; an account or holder of another family simply matches nothing.
        var query = db.Transactions.AsQueryable();
        if (request.AccountId is { } accountId)
        {
            query = query.Where(t => t.BankAccountId == accountId);
        }

        if (request.HolderUserId is { } holderId)
        {
            var held = db.BankAccountHolders.Where(h => h.UserId == holderId).Select(h => h.BankAccountId);
            query = query.Where(t => held.Contains(t.BankAccountId));
        }

        if (request.From is { } fromDate)
        {
            query = query.Where(t => t.BookingDate >= fromDate);
        }

        if (request.To is { } toDate)
        {
            query = query.Where(t => t.BookingDate <= toDate);
        }

        if (status is { } wanted)
        {
            query = query.Where(t => t.Status == wanted);
        }
        else
        {
            query = query.Where(t => t.Status == TransactionStatus.Booked || t.Status == TransactionStatus.Pending);
        }

        if (!string.IsNullOrWhiteSpace(request.Flag))
        {
            if (!string.Equals(request.Flag, "missing", StringComparison.OrdinalIgnoreCase))
            {
                return Result.Fail<TransactionPageDto>(ErrorKind.Invalid, "invalid-flag");
            }

            query = query.Where(t => t.MissingFromSourceAt != null && t.Status == TransactionStatus.Booked);
        }

        if (!string.IsNullOrEmpty(search))
        {
            // Core EF only (the dependency rule keeps provider functions out of this layer). EF translates ToLower() to the database's lower() but not ToLowerInvariant() or the
            // StringComparison overloads that CA1304, CA1311 and CA1862 ask for, so those three are off here: the column is lower-cased by the database, the term by us.
#pragma warning disable CA1304, CA1311, CA1862
            query = query.Where(t => (t.Description != null && t.Description.ToLower().Contains(search)) || (t.CounterpartyName != null && t.CounterpartyName.ToLower().Contains(search)));
#pragma warning restore CA1304, CA1311, CA1862
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(t => t.BookingDate)
            .ThenByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var accountIds = rows.Select(r => r.BankAccountId).Distinct().ToList();
        var names = (await db.BankAccounts.Where(a => accountIds.Contains(a.Id)).ToListAsync(cancellationToken)).ToDictionary(a => a.Id, AccountName);

        return Result.Ok(new TransactionPageDto(rows.Select(r => ToDto(r, names.GetValueOrDefault(r.BankAccountId) ?? "")).ToList(), total, page, pageSize));
    }

    public static string AccountName(BankAccount account) => account.DisplayName ?? account.Name ?? account.Product ?? account.IbanMasked?.Value ?? "";

    public static TransactionDto ToDto(Transaction t, string accountName) =>
        new(t.Id, t.BankAccountId, accountName, t.BookingDate, t.ValueDate, t.Amount.Amount, t.Amount.Currency.Code, t.Status.ToString(), t.CounterpartyName, t.Description, t.MissingFromSourceAt != null);
}

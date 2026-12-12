using System.Globalization;
using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.BankAccounts;

public sealed class GetAccountSummaryHandler(IAppDbContext db, TimeProvider clock) : IRequestHandler<GetAccountSummary, ValueTask<Result<AccountSummaryDto>>>
{
    public async ValueTask<Result<AccountSummaryDto>> Handle(GetAccountSummary request, CancellationToken cancellationToken)
    {
        DateOnly first;
        if (string.IsNullOrWhiteSpace(request.Month))
        {
            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            first = new DateOnly(today.Year, today.Month, 1);
        }
        else if (!DateOnly.TryParseExact(request.Month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out first))
        {
            return Result.Fail<AccountSummaryDto>(ErrorKind.Invalid, "invalid-month");
        }

        var account = await db.BankAccounts.SingleOrDefaultAsync(a => a.Id == request.BankAccountId, cancellationToken);
        if (account is null)
        {
            return Result.Fail<AccountSummaryDto>(ErrorKind.NotFound, "account-not-found");
        }

        var next = first.AddMonths(1);
        var month = db.Transactions.Where(t => t.BankAccountId == account.Id && t.BookingDate >= first && t.BookingDate < next);
        var booked = month.Where(t => t.Status == TransactionStatus.Booked);

        var bookedCount = await booked.CountAsync(cancellationToken);
        var pendingCount = await month.CountAsync(t => t.Status == TransactionStatus.Pending, cancellationToken);
        var pendingNet = await month.Where(t => t.Status == TransactionStatus.Pending).SumAsync(t => (decimal?)t.Amount.Amount, cancellationToken) ?? 0m;
        var firstDate = await booked.MinAsync(t => (DateOnly?)t.BookingDate, cancellationToken);
        var lastDate = await booked.MaxAsync(t => (DateOnly?)t.BookingDate, cancellationToken);
        var credits = await booked.Where(t => t.Amount.Amount > 0).SumAsync(t => (decimal?)t.Amount.Amount, cancellationToken) ?? 0m;
        var debits = await booked.Where(t => t.Amount.Amount < 0).SumAsync(t => (decimal?)t.Amount.Amount, cancellationToken) ?? 0m;

        // Superseded and cancelled rows are history of a pending movement, not movements: they must not stretch "how far back the import reached".
        var all = db.Transactions.Where(t => t.BankAccountId == account.Id && (t.Status == TransactionStatus.Booked || t.Status == TransactionStatus.Pending));
        var overall = new AccountOverallDto(
            await all.CountAsync(t => t.Status == TransactionStatus.Booked, cancellationToken),
            await all.CountAsync(t => t.Status == TransactionStatus.Pending, cancellationToken),
            await all.MinAsync(t => (DateOnly?)t.BookingDate, cancellationToken),
            await all.MaxAsync(t => (DateOnly?)t.BookingDate, cancellationToken));

        return Result.Ok(new AccountSummaryDto(account.Id, account.Currency.Code, first.ToString("yyyy-MM", CultureInfo.InvariantCulture), bookedCount, pendingCount, firstDate, lastDate, credits, debits, credits + debits, pendingNet, overall));
    }
}

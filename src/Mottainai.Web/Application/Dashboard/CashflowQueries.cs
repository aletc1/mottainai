using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Commands.Dashboard;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Dashboard;

/// <summary>The grouped reads behind the dashboard: one query per shape, over <see cref="TotalsQuery"/> so the holder weighting, the joint filter and the transfer exclusion are the ones every total uses.</summary>
public static class CashflowQueries
{
    public static IQueryable<AmountRow> Rows(IAppDbContext db, TransactionStatus status, DateOnly? from, DateOnly? to, DashboardScope scope) =>
        TotalsQuery.Rows(db, status, from, to, accountId: null, scope.HolderUserId, keepTransfers: false, scope.JointOnly);

    public static async Task<List<CategoryGroup>> ByCategoryAsync(IQueryable<AmountRow> rows, CancellationToken cancellationToken)
    {
        var raw = await rows
            .GroupBy(r => new { r.CategoryId, r.Currency })
            .Select(g => new
            {
                g.Key.CategoryId,
                g.Key.Currency,
                Credits = g.Sum(r => r.Amount > 0 ? r.Amount : 0m),
                Debits = g.Sum(r => r.Amount < 0 ? r.Amount : 0m),
                Count = g.Count(),
            })
            .ToListAsync(cancellationToken);

        return [.. raw.Select(g => new CategoryGroup(g.CategoryId, g.Currency.Code, g.Credits, g.Debits, g.Count))];
    }

    public static async Task<List<MonthGroup>> ByMonthAsync(IQueryable<AmountRow> rows, CancellationToken cancellationToken)
    {
        var raw = await rows
            .GroupBy(r => new { r.CategoryId, r.Currency, r.BookingDate.Year, r.BookingDate.Month })
            .Select(g => new
            {
                g.Key.CategoryId,
                g.Key.Currency,
                g.Key.Year,
                g.Key.Month,
                Credits = g.Sum(r => r.Amount > 0 ? r.Amount : 0m),
                Debits = g.Sum(r => r.Amount < 0 ? r.Amount : 0m),
                Count = g.Count(),
            })
            .ToListAsync(cancellationToken);

        return [.. raw.Select(g => new MonthGroup(g.CategoryId, g.Currency.Code, g.Year, g.Month, g.Credits, g.Debits, g.Count))];
    }

    /// <summary>The pending movements of the scope, apart: a signed net and a count per currency. They are never added to a total (docs/decisions/0010-pending-in-totals.md).</summary>
    public static async Task<Dictionary<string, (decimal Net, int Count)>> PendingAsync(IAppDbContext db, DateOnly from, DateOnly to, DashboardScope scope, CancellationToken cancellationToken)
    {
        var raw = await Rows(db, TransactionStatus.Pending, from, to, scope)
            .GroupBy(r => r.Currency)
            .Select(g => new { Currency = g.Key, Net = g.Sum(r => r.Amount), Count = g.Count() })
            .ToListAsync(cancellationToken);

        return raw.ToDictionary(g => g.Currency.Code, g => (g.Net, g.Count), StringComparer.Ordinal);
    }

    /// <summary>
    /// The booked movements typed as internal transfers (between the family's own accounts), apart: a signed net and a count per currency. They are in no total; when both sides of a transfer are connected they cancel, and
    /// what is left is money that went to, or came from, an account that is not.
    /// </summary>
    public static async Task<Dictionary<string, (decimal Net, int Count)>> InternalTransfersAsync(IAppDbContext db, DateOnly from, DateOnly to, DashboardScope scope, CancellationToken cancellationToken)
    {
        var raw = await TotalsQuery.Rows(db, TransactionStatus.Booked, from, to, accountId: null, scope.HolderUserId, keepTransfers: true, scope.JointOnly)
            .Where(r => r.MovementType == MovementType.InternalTransfer)
            .GroupBy(r => r.Currency)
            .Select(g => new { Currency = g.Key, Net = g.Sum(r => r.Amount), Count = g.Count() })
            .ToListAsync(cancellationToken);

        return raw.ToDictionary(g => g.Currency.Code, g => (g.Net, g.Count), StringComparer.Ordinal);
    }

    /// <summary>
    /// For each active account in scope (the holder's, or the joint ones), the first and last booked movement it has: the answer to "why does this look partial?". Accounts with no movement are listed with no dates.
    /// </summary>
    public static async Task<List<AccountCoverageDto>> CoverageAsync(IAppDbContext db, DashboardScope scope, CancellationToken cancellationToken)
    {
        var accounts = db.BankAccounts.Where(a => a.IsActive);
        if (scope.HolderUserId is { } holder)
        {
            var held = db.BankAccountHolders.Where(h => h.UserId == holder).Select(h => h.BankAccountId);
            accounts = accounts.Where(a => held.Contains(a.Id));
        }

        if (scope.JointOnly)
        {
            var joint = db.BankAccountHolders.GroupBy(h => h.BankAccountId).Where(g => g.Count() > 1).Select(g => g.Key);
            accounts = accounts.Where(a => joint.Contains(a.Id));
        }

        var ranges = await db.Transactions
            .Where(t => t.Status == TransactionStatus.Booked)
            .GroupBy(t => t.BankAccountId)
            .Select(g => new { AccountId = g.Key, First = g.Min(t => t.BookingDate), Last = g.Max(t => t.BookingDate) })
            .ToListAsync(cancellationToken);
        var byAccount = ranges.ToDictionary(r => r.AccountId);

        var rows = await accounts.Select(a => new { a.Id, a.DisplayName, a.Name, a.Product, a.IbanMasked }).ToListAsync(cancellationToken);

        return [.. rows
            .Select(a =>
            {
                byAccount.TryGetValue(a.Id, out var range);
                return new AccountCoverageDto(a.Id, a.DisplayName, a.Name, a.Product, a.IbanMasked?.Value, range?.First, range?.Last);
            })
            .OrderBy(c => c.First is null ? 1 : 0)
            .ThenBy(c => c.DisplayName ?? c.Name ?? c.Product ?? c.IbanMasked ?? "", StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>The first booked movement in scope, or null when there is none: how far back the figures can say anything.</summary>
    public static async Task<DateOnly?> HistoryStartAsync(IAppDbContext db, DashboardScope scope, CancellationToken cancellationToken) =>
        await Rows(db, TransactionStatus.Booked, null, null, scope).MinAsync(r => (DateOnly?)r.BookingDate, cancellationToken);
}

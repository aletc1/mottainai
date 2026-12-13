using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Classification;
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

    /// <summary>The first booked movement in scope, or null when there is none: how far back the figures can say anything.</summary>
    public static async Task<DateOnly?> HistoryStartAsync(IAppDbContext db, DashboardScope scope, CancellationToken cancellationToken) =>
        await Rows(db, TransactionStatus.Booked, null, null, scope).MinAsync(r => (DateOnly?)r.BookingDate, cancellationToken);
}

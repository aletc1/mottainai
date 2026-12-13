namespace Mottainai.Web.Application.Dashboard;

/// <summary>Period arithmetic the dashboard shares. Dates are calendar dates, never instants.</summary>
public static class DashboardPeriods
{
    public const int MaxDays = 3660;

    private const decimal DaysPerMonth = 30.4375m;

    /// <summary>The period asked for (the current month when none is), or null when it is not a valid one: a start after the end, too long, or a person and "joint" together.</summary>
    public static (DateOnly From, DateOnly To)? Resolve(DashboardScope scope, DateOnly today)
    {
        if (scope.HolderUserId is not null && scope.JointOnly)
        {
            return null;
        }

        if (scope.From is null && scope.To is null)
        {
            var first = new DateOnly(today.Year, today.Month, 1);
            return (first, first.AddMonths(1).AddDays(-1));
        }

        if (scope.From is not { } from || scope.To is not { } to || from > to || to.DayNumber - from.DayNumber > MaxDays)
        {
            return null;
        }

        return (from, to);
    }

    /// <summary>
    /// The share of the period that has gone by, from its first day to <paramref name="today"/> inclusive: 1 for a finished period, null for one that has not started. It scales "the usual" down to the usual to date,
    /// so a half-finished month is read against half a typical one (it assumes spending spreads evenly over the period).
    /// </summary>
    public static decimal? ElapsedFraction(DateOnly from, DateOnly to, DateOnly today)
    {
        if (today < from)
        {
            return null;
        }

        if (today >= to)
        {
            return 1m;
        }

        return (decimal)(today.DayNumber - from.DayNumber + 1) / (to.DayNumber - from.DayNumber + 1);
    }

    /// <summary>How many months the period is: exact for whole calendar months (a quarter is 3, a year 12), by length otherwise.</summary>
    public static decimal MonthsIn(DateOnly from, DateOnly to)
    {
        var wholeMonths = from.Day == 1 && to == new DateOnly(to.Year, to.Month, 1).AddMonths(1).AddDays(-1);
        return wholeMonths
            ? ((to.Year - from.Year) * 12) + to.Month - from.Month + 1
            : (to.DayNumber - from.DayNumber + 1) / DaysPerMonth;
    }
}

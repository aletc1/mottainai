namespace Mottainai.Web.Application.Banking.Sync;

/// <summary>
/// The scheduled windows, as instants. A window is a wall-clock time in a time zone (06:30 and 18:30 Madrid time), so its UTC instant moves by an hour when the clocks change: 05:30 UTC in winter
/// and 04:30 UTC in summer. A window is still planned for <paramref name="catchUp"/> after its time, so a restart or a deployment over the instant does not lose it. Pure.
/// </summary>
public sealed class SyncWindowPlanner(TimeZoneInfo zone, IReadOnlyList<TimeOnly> times, TimeSpan catchUp)
{
    /// <summary>The latest window at or before <paramref name="now"/> that is still within the catch-up time, or null.</summary>
    public DateTimeOffset? LatestWindow(DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        DateTimeOffset? latest = null;

        // Today and the two days before: enough for any catch-up that reaches back across midnight.
        for (var back = 0; back <= 2; back++)
        {
            foreach (var time in times)
            {
                var at = At(today.AddDays(-back), time);
                if (at <= now && (latest is null || at > latest))
                {
                    latest = at;
                }
            }
        }

        return latest is { } found && now - found <= catchUp ? found : null;
    }

    /// <summary>The instant of a local date and time. A time that does not exist (the hour skipped when the clocks go forward) is the hour after.</summary>
    public DateTimeOffset At(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        while (zone.IsInvalidTime(local))
        {
            local = local.AddHours(1);
        }

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, zone), TimeSpan.Zero);
    }
}

namespace Mottainai.Web.Application.Market;

/// <summary>Whether a venue is in session, when a session closes, and which session was the last to finish. A session belongs to the local date it closes on.</summary>
public sealed class ExchangeCalendar(IReadOnlyDictionary<string, ExchangeSchedule> schedules)
{
    public IEnumerable<string> Venues => schedules.Keys;

    public ExchangeSchedule Schedule(string venue) =>
        schedules.TryGetValue(venue, out var schedule) ? schedule : throw new ArgumentOutOfRangeException(nameof(venue), venue, "Unknown venue.");

    public bool IsOpen(string venue, DateTimeOffset now)
    {
        var schedule = Schedule(venue);
        if (schedule.AllDay)
        {
            return true;
        }

        var date = ZoneTime.LocalDate(schedule.Zone, now);
        var time = ZoneTime.LocalTime(schedule.Zone, now);
        if (!schedule.RunsThroughMidnight)
        {
            return schedule.Days.Contains(date.DayOfWeek) && time >= schedule.Open && time < schedule.Close;
        }

        // After the open the session is the next day's; before the close it is today's.
        var sessionDate = time >= schedule.Open ? date.AddDays(1) : date;

        return (time >= schedule.Open || time < schedule.Close) && schedule.Days.Contains(sessionDate.DayOfWeek);
    }

    /// <summary>The instant the session of a date ends.</summary>
    public DateTimeOffset CloseAt(string venue, DateOnly sessionDate)
    {
        var schedule = Schedule(venue);

        return schedule.AllDay ? new DateTimeOffset(sessionDate.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : ZoneTime.At(schedule.Zone, sessionDate, schedule.Close);
    }

    /// <summary>The date of the most recent session that has already closed: the day whose last bar is the newest one a refresh can find.</summary>
    public DateOnly LastCompletedSessionDate(string venue, DateTimeOffset now)
    {
        var schedule = Schedule(venue);
        var date = ZoneTime.LocalDate(schedule.Zone, now);
        for (var back = 0; back < 10; back++)
        {
            var candidate = date.AddDays(-back);
            if (schedule.Days.Contains(candidate.DayOfWeek) && CloseAt(venue, candidate) <= now)
            {
                return candidate;
            }
        }

        throw new InvalidOperationException($"No completed session found for {venue}.");
    }
}

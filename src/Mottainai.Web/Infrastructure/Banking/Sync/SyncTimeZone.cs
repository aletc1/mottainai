namespace Mottainai.Web.Infrastructure.Banking.Sync;

/// <summary>
/// Finds the time zone of the schedule. The production image is a chiseled one, which may carry no time zone database: for Europe/Madrid, the one zone the schedule is documented in, a rule of
/// the European Union stands in (daylight saving from the last Sunday of March at 01:00 UTC to the last Sunday of October at 01:00 UTC), so the windows stay right either way.
/// </summary>
public static class SyncTimeZone
{
    public static TimeZoneInfo Resolve(string id)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException) when (id == "Europe/Madrid")
        {
            return EuropeMadridByRule();
        }
    }

    public static TimeZoneInfo EuropeMadridByRule()
    {
        // Transition times are in local standard time for the start (02:00 = 01:00 UTC) and in daylight time for the end (03:00 = 01:00 UTC).
        var start = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 5, DayOfWeek.Sunday);
        var end = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 3, 0, 0), 10, 5, DayOfWeek.Sunday);
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(DateTime.MinValue.Date, DateTime.MaxValue.Date, TimeSpan.FromHours(1), start, end);

        return TimeZoneInfo.CreateCustomTimeZone("Europe/Madrid", TimeSpan.FromHours(1), "Madrid", "Madrid (CET)", "Madrid (CEST)", [rule]);
    }
}

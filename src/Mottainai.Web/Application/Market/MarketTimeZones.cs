namespace Mottainai.Web.Application.Market;

/// <summary>
/// Finds the time zone of a venue. The production image (<c>aspnet:10.0-noble-chiseled</c>) has no time zone database, so for the zones the venues use a built-in rule of the
/// European Union or of the United States stands in; a unit test compares each rule with the system zone hour by hour over a year. Another zone id needs tzdata in the image.
/// </summary>
public static class MarketTimeZones
{
    // Base (standard time) offset in hours of the zones that follow the EU rule: summer time from the last Sunday of March to the last Sunday of October, both at 01:00 UTC.
    private static readonly Dictionary<string, int> EuropeanZones = new(StringComparer.Ordinal)
    {
        ["Europe/Madrid"] = 1, ["Europe/Berlin"] = 1, ["Europe/Paris"] = 1, ["Europe/Amsterdam"] = 1, ["Europe/Rome"] = 1, ["Europe/Zurich"] = 1, ["Europe/Brussels"] = 1,
        ["Europe/Vienna"] = 1, ["Europe/Stockholm"] = 1, ["Europe/Copenhagen"] = 1, ["Europe/Oslo"] = 1,
        ["Europe/London"] = 0, ["Europe/Lisbon"] = 0,
        ["Europe/Helsinki"] = 2,
    };

    // United States: second Sunday of March at 02:00 local to the first Sunday of November at 02:00 local.
    private static readonly Dictionary<string, int> AmericanZones = new(StringComparer.Ordinal)
    {
        ["America/New_York"] = -5, ["America/Chicago"] = -6,
    };

    public static TimeZoneInfo Resolve(string id)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            if (id is "UTC" or "Etc/UTC")
            {
                return TimeZoneInfo.Utc;
            }

            if (EuropeanZones.TryGetValue(id, out var europeanBase))
            {
                return European(id, europeanBase);
            }

            if (AmericanZones.TryGetValue(id, out var americanBase))
            {
                return American(id, americanBase);
            }

            throw;
        }
    }

    public static TimeZoneInfo ByRule(string id) =>
        EuropeanZones.TryGetValue(id, out var europeanBase) ? European(id, europeanBase)
        : AmericanZones.TryGetValue(id, out var americanBase) ? American(id, americanBase)
        : throw new ArgumentOutOfRangeException(nameof(id), id, "No built-in rule for this zone.");

    public static bool HasRule(string id) => EuropeanZones.ContainsKey(id) || AmericanZones.ContainsKey(id);

    private static TimeZoneInfo European(string id, int baseHours)
    {
        // Both changes happen at 01:00 UTC: in local standard time at the start, in local daylight time (one hour later) at the end.
        var start = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 1 + baseHours, 0, 0), 3, 5, DayOfWeek.Sunday);
        var end = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2 + baseHours, 0, 0), 10, 5, DayOfWeek.Sunday);

        return Build(id, baseHours, start, end);
    }

    private static TimeZoneInfo American(string id, int baseHours)
    {
        var start = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 2, DayOfWeek.Sunday);
        var end = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 11, 1, DayOfWeek.Sunday);

        return Build(id, baseHours, start, end);
    }

    private static TimeZoneInfo Build(string id, int baseHours, TimeZoneInfo.TransitionTime start, TimeZoneInfo.TransitionTime end)
    {
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(DateTime.MinValue.Date, DateTime.MaxValue.Date, TimeSpan.FromHours(1), start, end);

        return TimeZoneInfo.CreateCustomTimeZone(id, TimeSpan.FromHours(baseHours), id, id, id, [rule]);
    }
}

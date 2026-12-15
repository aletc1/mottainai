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
        ["America/New_York"] = -5, ["America/Chicago"] = -6, ["America/Toronto"] = -5, ["America/Vancouver"] = -8,
    };

    // Zones that never change their clocks (INV-7: the markets of Asia that "Before you place an order" knows). Base offset of each.
    private static readonly Dictionary<string, TimeSpan> FixedZones = new(StringComparer.Ordinal)
    {
        ["Asia/Tokyo"] = TimeSpan.FromHours(9), ["Asia/Seoul"] = TimeSpan.FromHours(9), ["Asia/Hong_Kong"] = TimeSpan.FromHours(8), ["Asia/Singapore"] = TimeSpan.FromHours(8),
        ["Asia/Shanghai"] = TimeSpan.FromHours(8), ["Asia/Taipei"] = TimeSpan.FromHours(8), ["Asia/Kolkata"] = TimeSpan.FromHours(5.5),
    };

    // Southern hemisphere: summer time runs over the new year. Sydney and Auckland.
    private static readonly string[] SouthernZones = ["Australia/Sydney", "Pacific/Auckland"];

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

            if (FixedZones.TryGetValue(id, out var offset))
            {
                return TimeZoneInfo.CreateCustomTimeZone(id, offset, id, id);
            }

            if (SouthernZones.Contains(id))
            {
                return Southern(id);
            }

            throw;
        }
    }

    public static TimeZoneInfo ByRule(string id) =>
        EuropeanZones.TryGetValue(id, out var europeanBase) ? European(id, europeanBase)
        : AmericanZones.TryGetValue(id, out var americanBase) ? American(id, americanBase)
        : FixedZones.TryGetValue(id, out var offset) ? TimeZoneInfo.CreateCustomTimeZone(id, offset, id, id)
        : SouthernZones.Contains(id) ? Southern(id)
        : throw new ArgumentOutOfRangeException(nameof(id), id, "No built-in rule for this zone.");

    public static bool HasRule(string id) => EuropeanZones.ContainsKey(id) || AmericanZones.ContainsKey(id) || FixedZones.ContainsKey(id) || SouthernZones.Contains(id);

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

    private static TimeZoneInfo Southern(string id)
    {
        // Sydney: summer time from the first Sunday of October (02:00) to the first Sunday of April (03:00 summer time). Auckland: from the last Sunday of September (02:00) to the first Sunday of April (03:00).
        var baseHours = id == "Pacific/Auckland" ? 12 : 10;
        var start = id == "Pacific/Auckland"
            ? TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 9, 5, DayOfWeek.Sunday)
            : TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 10, 1, DayOfWeek.Sunday);
        var end = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 3, 0, 0), 4, 1, DayOfWeek.Sunday);

        return Build(id, baseHours, start, end);
    }

    private static TimeZoneInfo Build(string id, int baseHours, TimeZoneInfo.TransitionTime start, TimeZoneInfo.TransitionTime end)
    {
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(DateTime.MinValue.Date, DateTime.MaxValue.Date, TimeSpan.FromHours(1), start, end);

        return TimeZoneInfo.CreateCustomTimeZone(id, TimeSpan.FromHours(baseHours), id, id, id, [rule]);
    }
}

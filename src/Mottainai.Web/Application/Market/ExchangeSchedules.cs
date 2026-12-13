namespace Mottainai.Web.Application.Market;

public static class ExchangeSchedules
{
    public static readonly DayOfWeek[] Weekdays = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday];
    public static readonly DayOfWeek[] EveryDay = [.. Enum.GetValues<DayOfWeek>()];

    /// <summary>The venues of INV-1 with their usual hours. <c>Market:Exchanges</c> overrides any of them.</summary>
    public static IReadOnlyDictionary<string, ExchangeSchedule> Defaults() => new Dictionary<string, ExchangeSchedule>(StringComparer.Ordinal)
    {
        ["XETR"] = Day("Europe/Berlin", "09:00", "17:30"),
        ["BME"] = Day("Europe/Madrid", "09:00", "17:35"),
        ["XPAR"] = Day("Europe/Paris", "09:00", "17:30"),
        ["XAMS"] = Day("Europe/Amsterdam", "09:00", "17:30"),
        ["XMIL"] = Day("Europe/Rome", "09:00", "17:30"),
        ["XSWX"] = Day("Europe/Zurich", "09:00", "17:30"),
        ["XLON"] = Day("Europe/London", "08:00", "16:30"),
        ["XNYS"] = Day("America/New_York", "09:30", "16:00"),
        ["XNAS"] = Day("America/New_York", "09:30", "16:00"),
        // Globex: opens at 18:00 the evening before and closes at 17:00 New York time (a one-hour break each day, not modelled).
        ["COMEX"] = Day("America/New_York", "18:00", "17:00"),
        ["CRYPTO"] = new ExchangeSchedule(TimeZoneInfo.Utc, TimeOnly.MinValue, TimeOnly.MinValue, EveryDay, AllDay: true),
    };

    private static ExchangeSchedule Day(string zone, string open, string close) =>
        new(MarketTimeZones.Resolve(zone), TimeOnly.Parse(open, System.Globalization.CultureInfo.InvariantCulture), TimeOnly.Parse(close, System.Globalization.CultureInfo.InvariantCulture), Weekdays);
}

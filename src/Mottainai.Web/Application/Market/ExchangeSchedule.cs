namespace Mottainai.Web.Application.Market;

/// <summary>
/// The trading hours of a venue: its zone, when it opens and closes (local), and the days it trades. A close earlier than the open means the session runs through midnight and
/// belongs to the date it closes on (COMEX/Globex). <c>AllDay</c> is a venue that never closes (crypto). There is no holiday calendar: a day with no new bar is a no-op.
/// </summary>
public sealed record ExchangeSchedule(TimeZoneInfo Zone, TimeOnly Open, TimeOnly Close, DayOfWeek[] Days, bool AllDay = false)
{
    public bool RunsThroughMidnight => !AllDay && Close < Open;
}

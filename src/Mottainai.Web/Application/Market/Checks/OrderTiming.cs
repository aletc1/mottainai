using System.Globalization;

namespace Mottainai.Web.Application.Market.Checks;

/// <summary>"Before you place an order": what the market's hours say about an order placed now. A pure function of the hours, the instant and the parameters: ⓘ when the market is closed or at its break (the order will wait: a limit order is the way to say at what price), ⚠️ within the first or last minutes of the session, and always ⓘ the core/satellite reminder. No broker line: there is no source for it.</summary>
public static class OrderTiming
{
    public const string MarketClosed = "market-closed";
    public const string MarketBreak = "market-break";
    public const string SessionEdge = "session-edge";
    public const string HoursUnavailable = "hours-unavailable";
    public const string CoreSatellite = "core-satellite";

    public static IReadOnlyList<OrderLine> Evaluate(TradingSession? session, string? mic, DateTimeOffset now, CheckParameters p)
    {
        var lines = new List<OrderLine>();
        var market = mic ?? string.Empty;
        if (session is null)
        {
            lines.Add(Line(HoursUnavailable, CheckLevel.Info, [], [("market", market)]));
        }
        else
        {
            lines.AddRange(Hours(session, market, now, p));
        }

        lines.Add(Line(CoreSatellite, CheckLevel.Info, [("min", p.CoreSatelliteMinPct), ("max", p.CoreSatelliteMaxPct)], []));

        return lines;
    }

    private static IEnumerable<OrderLine> Hours(TradingSession session, string market, DateTimeOffset now, CheckParameters p)
    {
        var date = ZoneTime.LocalDate(session.Zone, now);
        var time = ZoneTime.LocalTime(session.Zone, now);
        var zone = session.Zone.Id;
        var tradingDay = date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
        var inBreak = session.BreakStart is { } from && session.BreakEnd is { } to && time >= from && time < to;

        if (tradingDay && time >= session.Open && time < session.Close && !inBreak)
        {
            var sinceOpen = (time - session.Open).TotalMinutes;
            var untilClose = (session.Close - time).TotalMinutes;
            if (sinceOpen < p.SessionEdgeMinutes)
            {
                yield return Line(SessionEdge, CheckLevel.Warn, [("minutes", p.SessionEdgeMinutes)], [("market", market), ("edge", "opening"), ("zone", zone)]);
            }
            else if (untilClose <= p.SessionEdgeMinutes)
            {
                yield return Line(SessionEdge, CheckLevel.Warn, [("minutes", p.SessionEdgeMinutes)], [("market", market), ("edge", "closing"), ("zone", zone)]);
            }

            yield break;
        }

        if (tradingDay && inBreak)
        {
            yield return Line(MarketBreak, CheckLevel.Info, [], [("market", market), ("reopens", Instant(ZoneTime.At(session.Zone, date, session.BreakEnd!.Value))), ("zone", zone)]);

            yield break;
        }

        // Closed: the next opening is today's if it is a trading day and the market has not opened yet, otherwise the next weekday's.
        var next = tradingDay && time < session.Open ? date : NextWeekday(date);
        yield return Line(MarketClosed, CheckLevel.Info, [], [("market", market), ("opens", Instant(ZoneTime.At(session.Zone, next, session.Open))), ("zone", zone)]);
    }

    private static DateOnly NextWeekday(DateOnly date)
    {
        var next = date.AddDays(1);
        while (next.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            next = next.AddDays(1);
        }

        return next;
    }

    private static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    private static OrderLine Line(string key, CheckLevel level, IEnumerable<(string Name, decimal Value)> figures, IEnumerable<(string Name, string Value)> labels) =>
        new(key, level, new SortedDictionary<string, decimal>(figures.ToDictionary(f => f.Name, f => f.Value), StringComparer.Ordinal), new SortedDictionary<string, string>(labels.ToDictionary(l => l.Name, l => l.Value), StringComparer.Ordinal));
}

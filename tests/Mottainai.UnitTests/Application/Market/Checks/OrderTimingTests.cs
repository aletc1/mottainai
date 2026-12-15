using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Checks;

namespace Mottainai.UnitTests.Application.Market.Checks;

public class OrderTimingTests
{
    private static readonly CheckParameters P = new();
    private static readonly IReadOnlyDictionary<string, TradingSession> Table = TradingHours.Defaults();

    private static IReadOnlyList<OrderLine> At(string mic, int year, int month, int day, int hour, int minute) =>
        OrderTiming.Evaluate(Table[mic], mic, new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero), P);

    private static string[] Keys(IReadOnlyList<OrderLine> lines) => [.. lines.Select(l => l.Key)];

    [Fact]
    public void MidSession_OnlyTheCoreSatelliteReminderRemains()
    {
        // Wednesday 2026-12-16 15:00 UTC is 10:00 in New York: open, well inside the session.
        var lines = At("XNYS", 2026, 12, 16, 15, 0);

        Keys(lines).ShouldBe([OrderTiming.CoreSatellite]);
        lines[0].Figures["min"].ShouldBe(5m);
        lines[0].Figures["max"].ShouldBe(10m);
    }

    [Theory]
    [InlineData(14, 30, "opening")] // 09:30 New York in winter: the first minute
    [InlineData(14, 44, "opening")] // 09:44
    [InlineData(20, 45, "closing")] // 15:45: the last quarter of an hour
    [InlineData(20, 59, "closing")]
    public void TheFirstAndTheLastFifteenMinutes_AreAWarning(int hour, int minute, string edge)
    {
        var lines = At("XNYS", 2026, 12, 16, hour, minute);

        var line = lines.Single(l => l.Key == OrderTiming.SessionEdge);
        line.Level.ShouldBe(CheckLevel.Warn);
        line.Labels["edge"].ShouldBe(edge);
        line.Figures["minutes"].ShouldBe(15m);
    }

    [Theory]
    [InlineData(14, 45)] // 09:45: just past the first quarter of an hour
    [InlineData(20, 44)] // 15:44: more than fifteen minutes to the close
    public void JustOutsideTheEdges_ThereIsNoWarning(int hour, int minute) =>
        Keys(At("XNYS", 2026, 12, 16, hour, minute)).ShouldBe([OrderTiming.CoreSatellite]);

    [Theory]
    [InlineData(2026, 12, 16, 21, 0, "2026-12-17T14:30:00Z")] // Wednesday 16:00 New York: closed, opens tomorrow
    [InlineData(2026, 12, 16, 12, 0, "2026-12-16T14:30:00Z")] // 07:00 New York: opens today
    [InlineData(2026, 12, 18, 22, 0, "2026-12-21T14:30:00Z")] // Friday evening: opens Monday
    [InlineData(2026, 12, 19, 15, 0, "2026-12-21T14:30:00Z")] // Saturday
    [InlineData(2026, 12, 20, 15, 0, "2026-12-21T14:30:00Z")] // Sunday
    public void WhenClosed_TheOrderWaitsForTheNextOpening(int year, int month, int day, int hour, int minute, string opens)
    {
        var lines = At("XNYS", year, month, day, hour, minute);

        var closed = lines.Single(l => l.Key == OrderTiming.MarketClosed);
        closed.Level.ShouldBe(CheckLevel.Info);
        closed.Labels["opens"].ShouldBe(opens);
        closed.Labels["market"].ShouldBe("XNYS");
    }

    [Fact]
    public void TheOpeningInstant_FollowsDaylightSavingTime()
    {
        // New York leaves winter time on Sunday 2027-03-14: the Friday before opens at 14:30 UTC and the Monday after at 13:30 UTC.
        At("XNYS", 2027, 3, 12, 22, 0).Single(l => l.Key == OrderTiming.MarketClosed).Labels["opens"].ShouldBe("2027-03-15T13:30:00Z");
        At("XNYS", 2027, 3, 11, 22, 0).Single(l => l.Key == OrderTiming.MarketClosed).Labels["opens"].ShouldBe("2027-03-12T14:30:00Z");
        // And in the middle of the first week of summer time, 09:35 New York is 13:35 UTC: still the first quarter of an hour.
        At("XNYS", 2027, 3, 16, 13, 35).Single(l => l.Key == OrderTiming.SessionEdge).Labels["edge"].ShouldBe("opening");
    }

    [Theory]
    [InlineData(2, 45, false)] // 11:45 in Tokyo: lunch
    [InlineData(2, 29, true)] // 11:29: still trading (the last minute before the break)
    [InlineData(3, 30, true)] // 12:30: reopened
    public void ALunchBreak_IsNotTheMarketBeingOpen(int hourUtc, int minute, bool open)
    {
        // 2026-12-16 is a Wednesday; Tokyo is nine hours ahead of UTC all year.
        var lines = At("XTKS", 2026, 12, 16, hourUtc, minute);

        Keys(lines).Contains(OrderTiming.MarketBreak).ShouldBe(!open);
        if (!open)
        {
            lines.Single(l => l.Key == OrderTiming.MarketBreak).Labels["reopens"].ShouldBe("2026-12-16T03:30:00Z");
            Keys(lines).ShouldNotContain(OrderTiming.MarketClosed);
        }
    }

    [Fact]
    public void AMarketWithNoHours_SaysSo()
    {
        var lines = OrderTiming.Evaluate(null, "XJSE", new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero), P);

        Keys(lines).ShouldBe([OrderTiming.HoursUnavailable, OrderTiming.CoreSatellite]);
        lines[0].Labels["market"].ShouldBe("XJSE");
        OrderTiming.Evaluate(null, null, new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero), P)[0].Key.ShouldBe(OrderTiming.HoursUnavailable);
    }

    [Fact]
    public void SydneyOpensAnHourEarlierInUtcInTheirSummer_AndTorontoFollowsNewYork()
    {
        // Sydney is UTC+11 in December and UTC+10 in July: 10:00 local is 23:00 UTC the evening before, or 00:00 UTC.
        At("XASX", 2026, 12, 16, 12, 0).Single(l => l.Key == OrderTiming.MarketClosed).Labels["opens"].ShouldBe("2026-12-16T23:00:00Z");
        At("XASX", 2026, 7, 15, 12, 0).Single(l => l.Key == OrderTiming.MarketClosed).Labels["opens"].ShouldBe("2026-07-16T00:00:00Z");
        At("XTSE", 2026, 12, 16, 21, 0).Single(l => l.Key == OrderTiming.MarketClosed).Labels["opens"].ShouldBe("2026-12-17T14:30:00Z");
    }

    [Fact]
    public void EveryDefaultMarket_HasHoursThatMakeSense()
    {
        foreach (var (mic, session) in Table)
        {
            session.Open.ShouldBeLessThan(session.Close, mic);
            if (session.BreakStart is { } start)
            {
                start.ShouldBeGreaterThan(session.Open, mic);
                session.BreakEnd.ShouldNotBeNull(mic);
                session.BreakEnd.Value.ShouldBeGreaterThan(start, mic);
                session.BreakEnd.Value.ShouldBeLessThan(session.Close, mic);
            }
        }

        foreach (var mic in new[] { "XTKS", "XHKG", "XASX", "XTSE", "XKRX", "XSES", "XNZE" })
        {
            Table.ContainsKey(mic).ShouldBeTrue(mic);
        }
    }

    [Fact]
    public void TheConfiguration_AddsAMarket_AndOverridesOneWithoutLosingTheRest()
    {
        var options = new Web.Infrastructure.Market.MarketOptions
        {
            TradingHours =
            {
                ["XJSE"] = new Web.Infrastructure.Market.TradingHoursOptions { TimeZone = "UTC", Open = "07:00", Close = "15:00" },
                ["XTKS"] = new Web.Infrastructure.Market.TradingHoursOptions { Close = "15:00" },
            },
        };

        var sessions = options.TradingSessions();

        sessions["XJSE"].Open.ShouldBe(new TimeOnly(7, 0));
        sessions["XTKS"].Close.ShouldBe(new TimeOnly(15, 0));
        sessions["XTKS"].Open.ShouldBe(new TimeOnly(9, 0)); // kept
        sessions["XTKS"].BreakStart.ShouldBe(new TimeOnly(11, 30)); // kept
        new TradingCalendar(sessions).Session("XNYS").ShouldNotBeNull();
        new TradingCalendar(sessions).Session("XXXX").ShouldBeNull();
        new TradingCalendar(sessions).Session(null).ShouldBeNull();
    }
}

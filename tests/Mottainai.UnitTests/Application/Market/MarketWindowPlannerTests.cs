using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.UnitTests.Application.Market;

public class MarketWindowPlannerTests
{
    private static readonly MarketWindowPlanner Planner = MarketWindowPlanner.Default(new ExchangeCalendar(ExchangeSchedules.Defaults()), TimeSpan.FromMinutes(30), TimeSpan.FromHours(6));

    private static DateTimeOffset Utc(int month, int day, int hour, int minute = 0) => new(2026, month, day, hour, minute, 0, TimeSpan.Zero);

    private static PlannedWindow? EndOfDay(DateTimeOffset now, string venue) =>
        Planner.Due(now).FirstOrDefault(w => w.Kind == MarketRunKind.EndOfDay && w.Scope == venue);

    [Fact]
    public void EndOfDay_IsCloseTimePlusTheDelay_InWinterAndInSummer()
    {
        // BME closes 17:35 Madrid, so the window is 18:05 local: 17:05 UTC on Friday 2026-03-27 (CET), 16:05 UTC on Monday 2026-03-30 (CEST)
        EndOfDay(Utc(3, 27, 17, 10), "BME")!.WindowAt.ShouldBe(Utc(3, 27, 17, 5));
        EndOfDay(Utc(3, 30, 16, 10), "BME")!.WindowAt.ShouldBe(Utc(3, 30, 16, 5));
    }

    [Fact]
    public void NewYork_InTheWeeksWhereTheUsAndTheEuDifferInDst_UsesTheUsOffset()
    {
        // 2026-03-16: New York on EDT (UTC-4): 16:00 close + 30 min = 16:30 local = 20:30 UTC. On 2026-01-14 (EST) it is 21:30 UTC.
        EndOfDay(Utc(3, 16, 20, 40), "XNYS")!.WindowAt.ShouldBe(Utc(3, 16, 20, 30));
        EndOfDay(Utc(1, 14, 21, 40), "XNYS")!.WindowAt.ShouldBe(Utc(1, 14, 21, 30));
    }

    [Fact]
    public void BeforeTheDelayHasPassed_NothingIsDueForThatSession()
    {
        // Xetra closes 17:30 Berlin = 16:30 UTC in January; at 16:45 UTC the 18:00 window has not come yet. The previous day's window is more than 6 hours old.
        EndOfDay(Utc(1, 14, 16, 45), "XETR").ShouldBeNull();
    }

    [Fact]
    public void AWindowMissedByARestart_IsStillPlanned_WhileItIsLessThanTheCatchUpLate()
    {
        EndOfDay(Utc(1, 14, 21, 0), "XETR")!.WindowAt.ShouldBe(Utc(1, 14, 17, 0)); // 4 h late
        EndOfDay(Utc(1, 14, 23, 30), "XETR").ShouldBeNull(); // 6.5 h late
    }

    [Fact]
    public void NoEndOfDayWindowsOnWeekends() => Planner.Due(Utc(1, 17, 18)).Where(w => w.Kind == MarketRunKind.EndOfDay).ShouldBeEmpty();

    [Fact]
    public void TheWindowInstant_IsDeterministic_SoTwoReplicasPlanTheSameRow()
    {
        var first = Planner.Due(Utc(1, 14, 17, 10));
        var second = Planner.Due(Utc(1, 14, 17, 40));

        first.Where(w => w.Kind == MarketRunKind.EndOfDay && w.Scope == "XETR").ShouldBe(second.Where(w => w.Kind == MarketRunKind.EndOfDay && w.Scope == "XETR"));
    }

    [Fact]
    public void Crypto_IsDailyAt0030Utc() => Planner.Due(Utc(1, 14, 0, 40)).ShouldContain(new PlannedWindow(MarketRunKind.Crypto, "CRYPTO", Utc(1, 14, 0, 30)));

    [Fact]
    public void TheCatalogue_IsWeekly_OnSundayAt0300Madrid_InWinterAndInSummer()
    {
        // 2026-01-18 is a Sunday in winter (03:00 CET = 02:00 UTC); 2026-07-12 is a Sunday in summer (03:00 CEST = 01:00 UTC)
        Planner.Due(Utc(1, 18, 2, 10)).ShouldContain(new PlannedWindow(MarketRunKind.Catalogue, "*", Utc(1, 18, 2)));
        Planner.Due(Utc(7, 12, 1, 10)).ShouldContain(new PlannedWindow(MarketRunKind.Catalogue, "*", Utc(7, 12, 1)));
        Planner.Due(Utc(1, 14, 2, 10)).Where(w => w.Kind == MarketRunKind.Catalogue).ShouldBeEmpty(); // a Wednesday
    }

    [Fact]
    public void Fx_RunsOnWeekdaysAfterTheEcbPublishes()
    {
        Planner.Due(Utc(1, 14, 15, 40)).ShouldContain(new PlannedWindow(MarketRunKind.Fx, "ECB", Utc(1, 14, 15, 30))); // 16:30 Berlin = 15:30 UTC
        Planner.Due(Utc(1, 17, 15, 40)).Where(w => w.Kind == MarketRunKind.Fx).ShouldBeEmpty(); // Saturday
    }

    [Fact]
    public void TheEuropeanSpringForward_DoesNotBreakTheXetraWindow()
    {
        // Sunday 2026-03-29 the clocks change; Monday 2026-03-30 Xetra closes 17:30 CEST = 15:30 UTC, window 18:00 CEST = 16:00 UTC
        EndOfDay(Utc(3, 30, 16, 10), "XETR")!.WindowAt.ShouldBe(Utc(3, 30, 16, 0));
    }

    [Fact]
    public void TheFundamentals_RunNightlyAt0145Madrid_AndTheLeisWeeklyOnSundayAt0430()
    {
        // 01:45 CET = 00:45 UTC in winter, 01:45 CEST = 23:45 UTC the evening before in summer
        Planner.Due(Utc(1, 14, 0, 50)).ShouldContain(new PlannedWindow(MarketRunKind.Fundamentals, "*", Utc(1, 14, 0, 45)));
        Planner.Due(Utc(7, 14, 0, 0)).ShouldContain(new PlannedWindow(MarketRunKind.Fundamentals, "*", Utc(7, 13, 23, 45)));
        Planner.Due(Utc(1, 18, 3, 40)).ShouldContain(new PlannedWindow(MarketRunKind.Gleif, "*", Utc(1, 18, 3, 30)));
        Planner.Due(Utc(1, 14, 3, 40)).Where(w => w.Kind == MarketRunKind.Gleif).ShouldBeEmpty(); // a Wednesday
    }

    [Fact]
    public void TheWikidataRun_IsWeeklyOnSundayAt0500Madrid()
    {
        Planner.Due(Utc(1, 18, 4, 10)).ShouldContain(new PlannedWindow(MarketRunKind.Wikidata, "*", Utc(1, 18, 4, 0)));
        Planner.Due(Utc(1, 14, 4, 10)).Where(w => w.Kind == MarketRunKind.Wikidata).ShouldBeEmpty(); // a Wednesday
    }

    [Fact]
    public void TheEsefRun_IsNightlyAt0410Madrid_InWinterAndInSummer()
    {
        // 04:10 CET = 03:10 UTC in winter, 04:10 CEST = 02:10 UTC in summer
        Planner.Due(Utc(1, 14, 3, 15)).ShouldContain(new PlannedWindow(MarketRunKind.Esef, "*", Utc(1, 14, 3, 10)));
        Planner.Due(Utc(7, 14, 2, 15)).ShouldContain(new PlannedWindow(MarketRunKind.Esef, "*", Utc(7, 14, 2, 10)));
        Planner.Due(Utc(1, 14, 3, 0)).Where(w => w.Kind == MarketRunKind.Esef && w.WindowAt == Utc(1, 14, 3, 10)).ShouldBeEmpty();
    }

    [Fact]
    public void TheSecRun_IsNightlyAt0305Madrid_InWinterAndInSummer()
    {
        // 03:05 CET = 02:05 UTC in winter, 03:05 CEST = 01:05 UTC in summer
        Planner.Due(Utc(1, 14, 2, 10)).ShouldContain(new PlannedWindow(MarketRunKind.Sec, "*", Utc(1, 14, 2, 5)));
        Planner.Due(Utc(7, 14, 1, 10)).ShouldContain(new PlannedWindow(MarketRunKind.Sec, "*", Utc(7, 14, 1, 5)));
        Planner.Due(Utc(1, 14, 2, 0)).Where(w => w.Kind == MarketRunKind.Sec && w.WindowAt == Utc(1, 14, 2, 5)).ShouldBeEmpty();
    }

    [Fact]
    public void TheFunnel_RunsOnMondayAtSixInMadrid_InWinterAndInSummer()
    {
        // 06:00 CET = 05:00 UTC on Monday 2026-01-12; 06:00 CEST = 04:00 UTC on Monday 2026-07-06.
        Planner.Due(Utc(1, 12, 5, 30)).ShouldContain(new PlannedWindow(MarketRunKind.Funnel, "*", Utc(1, 12, 5, 0)));
        Planner.Due(Utc(7, 6, 4, 30)).ShouldContain(new PlannedWindow(MarketRunKind.Funnel, "*", Utc(7, 6, 4, 0)));
        Planner.Due(Utc(1, 12, 4, 30)).Where(w => w.Kind == MarketRunKind.Funnel).ShouldBeEmpty(); // not yet
        Planner.Due(Utc(1, 14, 5, 30)).Where(w => w.Kind == MarketRunKind.Funnel).ShouldBeEmpty(); // a Wednesday
    }

    [Fact]
    public void TheChecks_RunNightlyAt2330Madrid_InWinterAndInSummer()
    {
        // 23:30 CET = 22:30 UTC in winter, 23:30 CEST = 21:30 UTC in summer; after New York's end-of-day window (22:00 Madrid time plus the delay).
        Planner.Due(Utc(1, 14, 22, 45)).ShouldContain(new PlannedWindow(MarketRunKind.Checks, "*", Utc(1, 14, 22, 30)));
        Planner.Due(Utc(7, 14, 21, 45)).ShouldContain(new PlannedWindow(MarketRunKind.Checks, "*", Utc(7, 14, 21, 30)));
        Planner.Due(Utc(1, 14, 22, 0)).Where(w => w.Kind == MarketRunKind.Checks && w.WindowAt == Utc(1, 14, 22, 30)).ShouldBeEmpty();
    }
}

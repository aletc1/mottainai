using Mottainai.Web.Application.Banking.Sync;
using Mottainai.Web.Infrastructure.Banking.Sync;

namespace Mottainai.UnitTests.Application.Banking.Sync;

public class SyncWindowPlannerTests
{
    private static readonly TimeZoneInfo Madrid = SyncTimeZone.EuropeMadridByRule();
    private static readonly TimeOnly[] Times = [new(6, 30), new(18, 30)];

    private static SyncWindowPlanner Planner(TimeSpan? catchUp = null, TimeZoneInfo? zone = null) => new(zone ?? Madrid, Times, catchUp ?? TimeSpan.FromHours(6));

    private static DateTimeOffset Utc(string iso) => DateTimeOffset.Parse(iso, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal);

    [Theory]
    [InlineData("2026-01-15", "2026-01-15T05:30:00Z", "2026-01-15T17:30:00Z")] // winter: UTC+1
    [InlineData("2026-07-15", "2026-07-15T04:30:00Z", "2026-07-15T16:30:00Z")] // summer: UTC+2
    [InlineData("2026-03-28", "2026-03-28T05:30:00Z", "2026-03-28T17:30:00Z")] // the day before the clocks go forward
    [InlineData("2026-03-29", "2026-03-29T04:30:00Z", "2026-03-29T16:30:00Z")] // the day they do (at 02:00 local): both windows are already in summer time
    [InlineData("2026-10-25", "2026-10-25T05:30:00Z", "2026-10-25T17:30:00Z")] // the day they go back (at 03:00 local): both are in winter time
    public void TheLocalTimes_AreTheSameOnTheWallClock_AndMoveInUtcWithDaylightSaving(string day, string morning, string evening)
    {
        var date = DateOnly.Parse(day, System.Globalization.CultureInfo.InvariantCulture);

        Planner().At(date, Times[0]).ShouldBe(Utc(morning));
        Planner().At(date, Times[1]).ShouldBe(Utc(evening));
    }

    // What production calls. On a machine with no tz database (the chiseled image) this is the rule; elsewhere the system zone: the answer must be the same.
    [Theory]
    [InlineData("2026-01-15", "05:30:00Z", "17:30:00Z")]
    [InlineData("2026-07-15", "04:30:00Z", "16:30:00Z")]
    [InlineData("2026-03-29", "04:30:00Z", "16:30:00Z")]
    [InlineData("2026-10-25", "05:30:00Z", "17:30:00Z")]
    public void TheResolvedZone_PutsTheWindowsAtTheRightInstants_WhateverTheMachineHas(string date, string morning, string evening)
    {
        var planner = new SyncWindowPlanner(SyncTimeZone.Resolve("Europe/Madrid"), Times, TimeSpan.FromHours(6));

        planner.At(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), Times[0]).ShouldBe(Utc($"{date}T{morning}"));
        planner.At(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), Times[1]).ShouldBe(Utc($"{date}T{evening}"));
    }

    [Fact]
    public void TheRuleBasedZone_AgreesWithTheSystemOne_ForEveryHourOfAYear()
    {
        TimeZoneInfo system;
        try
        {
            system = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");
        }
        catch (TimeZoneNotFoundException)
        {
            return; // No tz database on this machine: the rule is all there is.
        }

        for (var at = Utc("2026-01-01T00:00:00Z"); at < Utc("2027-01-01T00:00:00Z"); at = at.AddMinutes(30))
        {
            Madrid.GetUtcOffset(at).ShouldBe(system.GetUtcOffset(at), at.ToString("o", System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    [Theory]
    [InlineData("2026-01-15T05:29:59Z", null)] // before the first window of the day... the evening one of the day before is 11 h ago: outside the catch-up
    [InlineData("2026-01-15T05:30:00Z", "2026-01-15T05:30:00Z")]
    [InlineData("2026-01-15T11:29:59Z", "2026-01-15T05:30:00Z")] // still inside the six hours
    [InlineData("2026-01-15T11:30:01Z", null)]
    [InlineData("2026-01-15T17:30:00Z", "2026-01-15T17:30:00Z")]
    [InlineData("2026-01-15T23:00:00Z", "2026-01-15T17:30:00Z")]
    public void AWindow_IsDueAtItsTime_AndForTheCatchUpTimeAfterIt(string now, string? expected) =>
        Planner().LatestWindow(Utc(now)).ShouldBe(expected is null ? null : Utc(expected));

    [Fact]
    public void ACatchUpThatReachesBackAcrossMidnight_FindsTheEveningWindowOfTheDayBefore()
    {
        // 00:30 local on 16 January is 23:30 UTC on the 15th; the 18:30 local window was six hours before.
        Planner(TimeSpan.FromHours(8)).LatestWindow(Utc("2026-01-15T23:30:00Z")).ShouldBe(Utc("2026-01-15T17:30:00Z"));
        Planner(TimeSpan.FromHours(8)).LatestWindow(Utc("2026-01-16T01:00:00Z")).ShouldBe(Utc("2026-01-15T17:30:00Z")); // 7.5 h after it, inside the 8 h
        Planner(TimeSpan.FromHours(8)).LatestWindow(Utc("2026-01-16T04:00:00Z")).ShouldBeNull(); // 10.5 h after it
    }

    [Fact]
    public void ATimeInTheHourThatDoesNotExist_IsTheHourAfter()
    {
        // 02:30 local does not exist on 29 March 2026 (02:00 becomes 03:00).
        var planner = new SyncWindowPlanner(Madrid, [new TimeOnly(2, 30)], TimeSpan.FromHours(6));

        planner.At(new DateOnly(2026, 3, 29), new TimeOnly(2, 30)).ShouldBe(Utc("2026-03-29T01:30:00Z")); // 03:30 local
    }

    [Fact]
    public void WithNoWindows_NothingIsDue() => new SyncWindowPlanner(Madrid, [], TimeSpan.FromHours(6)).LatestWindow(Utc("2026-01-15T12:00:00Z")).ShouldBeNull();
}

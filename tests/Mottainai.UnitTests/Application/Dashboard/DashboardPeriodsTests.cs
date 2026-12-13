using Mottainai.Web.Application.Dashboard;

namespace Mottainai.UnitTests.Application.Dashboard;

public sealed class DashboardPeriodsTests
{
    private static readonly DateOnly From = new(2026, 3, 1);
    private static readonly DateOnly To = new(2026, 3, 31);

    [Fact]
    public void ElapsedFraction_CountsTodayAsADayGoneBy()
    {
        DashboardPeriods.ElapsedFraction(From, To, new DateOnly(2026, 3, 1)).ShouldBe(1m / 31m);
        DashboardPeriods.ElapsedFraction(From, To, new DateOnly(2026, 3, 15)).ShouldBe(15m / 31m);
    }

    [Fact]
    public void ElapsedFraction_IsWholeOnceThePeriodIsOver()
    {
        DashboardPeriods.ElapsedFraction(From, To, To).ShouldBe(1m);
        DashboardPeriods.ElapsedFraction(From, To, new DateOnly(2026, 4, 10)).ShouldBe(1m);
    }

    [Fact]
    public void ElapsedFraction_IsNullBeforeThePeriodStarts() =>
        DashboardPeriods.ElapsedFraction(From, To, new DateOnly(2026, 2, 28)).ShouldBeNull();
}

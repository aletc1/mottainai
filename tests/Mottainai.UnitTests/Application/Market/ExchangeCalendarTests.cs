using Mottainai.Web.Application.Market;

namespace Mottainai.UnitTests.Application.Market;

public class ExchangeCalendarTests
{
    private static readonly ExchangeCalendar Calendar = new(ExchangeSchedules.Defaults());

    private static DateTimeOffset Utc(int month, int day, int hour, int minute = 0) => new(2026, month, day, hour, minute, 0, TimeSpan.Zero);

    [Fact]
    public void Xetra_IsOpenInSessionOnAWeekday_AndClosedAtNightAndOnWeekends()
    {
        Calendar.IsOpen("XETR", Utc(1, 14, 10)).ShouldBeTrue(); // Wednesday 11:00 Berlin
        Calendar.IsOpen("XETR", Utc(1, 14, 16, 30)).ShouldBeFalse(); // 17:30 Berlin: closed
        Calendar.IsOpen("XETR", Utc(1, 14, 7, 59)).ShouldBeFalse(); // 08:59 Berlin: not yet
        Calendar.IsOpen("XETR", Utc(1, 17, 10)).ShouldBeFalse(); // Saturday
    }

    [Fact]
    public void TheOpeningHour_FollowsDaylightSavingTime()
    {
        // 2026-03-27 is CET (open 09:00 = 08:00 UTC); 2026-03-30 is CEST (open 09:00 = 07:00 UTC)
        Calendar.IsOpen("BME", Utc(3, 27, 7, 30)).ShouldBeFalse();
        Calendar.IsOpen("BME", Utc(3, 27, 8, 30)).ShouldBeTrue();
        Calendar.IsOpen("BME", Utc(3, 30, 7, 30)).ShouldBeTrue();
    }

    [Fact]
    public void NewYork_InTheWeeksWhenTheUsAndTheEuDifferInDst_StillOpensAt0930Local()
    {
        // 2026-03-16: the US is on EDT already (UTC-4), Europe still on winter time: 09:30 New York = 13:30 UTC
        Calendar.IsOpen("XNYS", Utc(3, 16, 13, 29)).ShouldBeFalse();
        Calendar.IsOpen("XNYS", Utc(3, 16, 13, 31)).ShouldBeTrue();
    }

    [Fact]
    public void Crypto_NeverCloses() => Calendar.IsOpen("CRYPTO", Utc(1, 17, 3)).ShouldBeTrue();

    [Fact]
    public void Comex_RunsThroughMidnight_ClosedFromFridayCloseToSundayEvening()
    {
        // winter: New York is UTC-5. Friday 2026-01-16 17:00 ET = 22:00 UTC is the close; Sunday 2026-01-18 18:00 ET = 23:00 UTC is the open.
        Calendar.IsOpen("COMEX", Utc(1, 16, 21, 59)).ShouldBeTrue();
        Calendar.IsOpen("COMEX", Utc(1, 16, 22, 1)).ShouldBeFalse();
        Calendar.IsOpen("COMEX", Utc(1, 17, 12)).ShouldBeFalse(); // Saturday
        Calendar.IsOpen("COMEX", Utc(1, 18, 22, 59)).ShouldBeFalse();
        Calendar.IsOpen("COMEX", Utc(1, 18, 23, 1)).ShouldBeTrue(); // Sunday evening: Monday's session
    }

    [Fact]
    public void LastCompletedSession_OnASunday_IsFriday()
    {
        // Sunday 2026-12-13: Xetra's last completed session is Friday the 11th
        Calendar.LastCompletedSessionDate("XETR", new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero)).ShouldBe(new DateOnly(2026, 12, 11));
    }

    [Fact]
    public void LastCompletedSession_DuringTheDay_IsYesterday_AndAfterTheClose_IsToday()
    {
        Calendar.LastCompletedSessionDate("XETR", Utc(1, 14, 10)).ShouldBe(new DateOnly(2026, 1, 13));
        Calendar.LastCompletedSessionDate("XETR", Utc(1, 14, 17)).ShouldBe(new DateOnly(2026, 1, 14));
    }

    [Fact]
    public void AnUnknownVenue_IsAnError() => Should.Throw<ArgumentOutOfRangeException>(() => Calendar.IsOpen("NOPE", Utc(1, 14, 10)));
}

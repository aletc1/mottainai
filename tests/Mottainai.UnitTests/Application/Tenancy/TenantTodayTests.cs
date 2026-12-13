using System.Globalization;
using Mottainai.Web.Application.Tenancy;

namespace Mottainai.UnitTests.Application.Tenancy;

public class TenantTodayTests
{
    [Theory]
    [InlineData("2026-03-31T23:30:00Z", "Europe/Madrid", "2026-04-01")] // CEST, UTC+2
    [InlineData("2026-03-31T21:59:00Z", "Europe/Madrid", "2026-03-31")]
    [InlineData("2026-12-31T23:30:00Z", "Europe/Madrid", "2027-01-01")] // CET, UTC+1
    [InlineData("2026-12-31T22:59:00Z", "Europe/Madrid", "2026-12-31")]
    [InlineData("2026-03-31T23:30:00Z", "UTC", "2026-03-31")]
    public void TheDate_IsTheOneOfTheFamilysZone(string instant, string zone, string expected)
        => TenantToday.At(DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture), zone).ShouldBe(DateOnly.Parse(expected, CultureInfo.InvariantCulture));

    [Fact]
    public void Madrid_WorksWithoutATimeZoneDatabase()
    {
        // The fallback rule used when the image carries no tz database must agree with the real zone on the boundaries.
        var rule = TenantTimeZone.EuropeMadridByRule();

        TimeZoneInfo.ConvertTime(DateTimeOffset.Parse("2026-03-31T23:30:00Z", CultureInfo.InvariantCulture), rule).Offset.ShouldBe(TimeSpan.FromHours(2));
        TimeZoneInfo.ConvertTime(DateTimeOffset.Parse("2026-12-31T23:30:00Z", CultureInfo.InvariantCulture), rule).Offset.ShouldBe(TimeSpan.FromHours(1));
    }
}

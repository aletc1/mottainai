using Mottainai.Web.Application.Market;

namespace Mottainai.UnitTests.Application.Market;

public class MarketTimeZonesTests
{
    [Theory]
    [InlineData("Europe/Madrid")]
    [InlineData("Europe/Berlin")]
    [InlineData("Europe/Paris")]
    [InlineData("Europe/Amsterdam")]
    [InlineData("Europe/London")]
    [InlineData("America/New_York")]
    [InlineData("America/Chicago")]
    [InlineData("America/Toronto")]
    [InlineData("Asia/Tokyo")]
    [InlineData("Asia/Seoul")]
    [InlineData("Asia/Hong_Kong")]
    [InlineData("Asia/Singapore")]
    [InlineData("Asia/Shanghai")]
    [InlineData("Asia/Taipei")]
    [InlineData("Asia/Kolkata")]
    [InlineData("Australia/Sydney")]
    [InlineData("Pacific/Auckland")]
    public void TheBuiltInRule_GivesTheSameOffsetAsTheSystemZone_EveryHourOfTwoYears(string id)
    {
        var rule = MarketTimeZones.ByRule(id);
        var system = TimeZoneInfo.FindSystemTimeZoneById(id);

        for (var instant = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero); instant < new DateTimeOffset(2028, 1, 1, 0, 0, 0, TimeSpan.Zero); instant = instant.AddHours(1))
        {
            TimeZoneInfo.ConvertTime(instant, rule).Offset.ShouldBe(TimeZoneInfo.ConvertTime(instant, system).Offset, $"{id} at {instant:u}");
        }
    }

    [Fact]
    public void AnUnknownZone_IsNotInventedByTheRules() => Should.Throw<ArgumentOutOfRangeException>(() => MarketTimeZones.ByRule("Asia/Dubai"));
}

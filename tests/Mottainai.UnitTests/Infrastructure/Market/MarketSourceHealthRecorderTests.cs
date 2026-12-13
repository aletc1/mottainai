using Mottainai.Web.Infrastructure.Market;

namespace Mottainai.UnitTests.Infrastructure.Market;

public class MarketSourceHealthRecorderTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 9, 10, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void ConsecutiveFailures_CountUp_AndASuccessResetsThem()
    {
        var clock = new Clock();
        var health = new MarketSourceHealthRecorder(clock);

        health.Record("yahoo", false, "rate-limited");
        health.Record("yahoo", false, "rate-limited");
        health.Snapshot().ShouldHaveSingleItem().ConsecutiveFailures.ShouldBe(2);

        clock.Now = clock.Now.AddMinutes(5);
        health.Record("yahoo", true, null);

        var snapshot = health.Snapshot().ShouldHaveSingleItem();
        snapshot.ConsecutiveFailures.ShouldBe(0);
        snapshot.LastSuccessAt.ShouldBe(clock.Now);
        snapshot.LastErrorCode.ShouldBe("rate-limited");
    }
}

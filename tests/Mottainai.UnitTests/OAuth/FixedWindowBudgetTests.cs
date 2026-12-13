using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.UnitTests.OAuth;

public class FixedWindowBudgetTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 13, 8, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void ItAllowsTheLimit_ThenRefuses_ThenRefillsWhenTheWindowPasses()
    {
        var clock = new Clock();
        var budget = new FixedWindowBudget(3, TimeSpan.FromMinutes(1), clock);

        Enumerable.Range(0, 3).All(_ => budget.TryTake()).ShouldBeTrue();
        budget.TryTake().ShouldBeFalse();

        clock.Now += TimeSpan.FromSeconds(59);
        budget.TryTake().ShouldBeFalse();
        clock.Now += TimeSpan.FromSeconds(2);
        budget.TryTake().ShouldBeTrue();
    }
}

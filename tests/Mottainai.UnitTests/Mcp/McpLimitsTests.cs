using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.OAuth;
using Mottainai.Web.Mcp;

namespace Mottainai.UnitTests.Mcp;

public class McpLimitsTests
{
    private static IOptions<McpOptions> Options(Action<McpOptions> configure)
    {
        var options = new McpOptions();
        configure(options);
        return Microsoft.Extensions.Options.Options.Create(options);
    }

    [Fact]
    public async Task TheConnectionWindow_RefusesTheCallPastItsBudget_WithARetryAfter()
    {
        using var limits = new McpRateLimits(Options(o => (o.CallsPerMinutePerConnection, o.CallsPerMinutePerUser) = (2, 100)));
        var user = Guid.NewGuid();

        using var first = await limits.AdmitAsync("a", user, TestContext.Current.CancellationToken);
        using var second = await limits.AdmitAsync("a", user, TestContext.Current.CancellationToken);
        using var third = await limits.AdmitAsync("a", user, TestContext.Current.CancellationToken);
        using var other = await limits.AdmitAsync("b", user, TestContext.Current.CancellationToken);

        first.Admitted.ShouldBeTrue();
        second.Admitted.ShouldBeTrue();
        third.Admitted.ShouldBeFalse();
        third.RetryAfterSeconds.ShouldBeGreaterThan(0);
        other.Admitted.ShouldBeTrue("another connection has its own window");
    }

    [Fact]
    public async Task TheUserWindow_CountsEveryConnectionOfThePerson()
    {
        using var limits = new McpRateLimits(Options(o => (o.CallsPerMinutePerConnection, o.CallsPerMinutePerUser) = (100, 2)));
        var user = Guid.NewGuid();

        using var one = await limits.AdmitAsync("a", user, TestContext.Current.CancellationToken);
        using var two = await limits.AdmitAsync("b", user, TestContext.Current.CancellationToken);
        using var three = await limits.AdmitAsync("c", user, TestContext.Current.CancellationToken);
        using var someoneElse = await limits.AdmitAsync("d", Guid.NewGuid(), TestContext.Current.CancellationToken);

        three.Admitted.ShouldBeFalse();
        someoneElse.Admitted.ShouldBeTrue();
    }

    [Fact]
    public async Task Concurrency_IsCheckedFirst_ARefusedCallSpendsNoWindowPermit()
    {
        using var limits = new McpRateLimits(Options(o => (o.ConcurrentCallsPerConnection, o.QueuedCallsPerConnection, o.CallsPerMinutePerConnection) = (1, 0, 3)));
        var user = Guid.NewGuid();

        var held = await limits.AdmitAsync("a", user, TestContext.Current.CancellationToken);
        for (var i = 0; i < 10; i++)
        {
            using var refused = await limits.AdmitAsync("a", user, TestContext.Current.CancellationToken);
            refused.Admitted.ShouldBeFalse();
        }

        held.Dispose();
        using var again = await limits.AdmitAsync("a", user, TestContext.Current.CancellationToken);
        again.Admitted.ShouldBeTrue("the ten refused calls did not burn the three permits of the window");
    }

    [Fact]
    public void TheWriteQuota_IsPerConnectionAndPerUser_AndSaysHowLongToWait()
    {
        using var quota = new McpWriteQuota(Options(o => (o.WritesPerMinutePerConnection, o.WritesPerMinutePerUser) = (2, 3)));
        var user = Guid.NewGuid();

        quota.TryTake("a", user).ShouldBe(0);
        quota.TryTake("a", user).ShouldBe(0);
        quota.TryTake("a", user).ShouldBeGreaterThan(0);
        quota.TryTake("b", user).ShouldBe(0, "a second connection has its own budget");
        quota.TryTake("c", user).ShouldBeGreaterThan(0, "but the person's budget of three is spent");
    }
}

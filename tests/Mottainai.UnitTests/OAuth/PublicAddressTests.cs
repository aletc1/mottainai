using System.Net;
using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.UnitTests.OAuth;

public class PublicAddressTests
{
    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("160.79.104.10")]
    [InlineData("2606:4700:4700::1111")]
    [InlineData("2a00:1450:4003:80f::200e")]
    public void APublicAddress_IsPublic(string address) => PublicAddress.IsPublic(IPAddress.Parse(address)).ShouldBeTrue();

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("127.1.2.3")]
    [InlineData("0.0.0.0")]
    [InlineData("10.0.0.1")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.255")]
    [InlineData("192.168.1.1")]
    [InlineData("169.254.169.254")]
    [InlineData("100.64.0.1")]
    [InlineData("100.127.255.255")]
    [InlineData("192.0.0.8")]
    [InlineData("192.0.2.1")]
    [InlineData("198.18.0.1")]
    [InlineData("198.51.100.1")]
    [InlineData("203.0.113.1")]
    [InlineData("224.0.0.1")]
    [InlineData("240.0.0.1")]
    [InlineData("255.255.255.255")]
    [InlineData("::1")]
    [InlineData("::")]
    [InlineData("fe80::1")]
    [InlineData("fc00::1")]
    [InlineData("fd12:3456::1")]
    [InlineData("ff02::1")]
    [InlineData("2001:db8::1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("::ffff:10.0.0.1")]
    [InlineData("::ffff:169.254.169.254")]
    [InlineData("64:ff9b::7f00:1")]
    [InlineData("2002:7f00:1::1")]
    public void ANonPublicAddress_IsRefused(string address) => PublicAddress.IsPublic(IPAddress.Parse(address)).ShouldBeFalse();

    [Theory]
    [InlineData("172.15.255.255")]
    [InlineData("172.32.0.1")]
    [InlineData("100.63.255.255")]
    [InlineData("100.128.0.1")]
    [InlineData("169.253.0.1")]
    public void TheEdgesOfTheRanges_AreNotOverBlocked(string address) => PublicAddress.IsPublic(IPAddress.Parse(address)).ShouldBeTrue();
}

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

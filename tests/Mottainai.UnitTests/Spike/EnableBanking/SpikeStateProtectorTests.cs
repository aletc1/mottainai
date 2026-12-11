using Microsoft.AspNetCore.DataProtection;
using Mottainai.Web.Spike.EnableBanking;

namespace Mottainai.UnitTests.Spike.EnableBanking;

public class SpikeStateProtectorTests
{
    private readonly SpikeStateProtector _protector = new(new EphemeralDataProtectionProvider());

    [Fact]
    public void TryConsume_ReturnsWhatWasProtected()
    {
        var state = _protector.TryConsume(_protector.Protect("alex-1", "Mock ASPSP", "FI"));

        state.ShouldNotBeNull();
        state.App.ShouldBe("alex-1");
        state.Aspsp.ShouldBe("Mock ASPSP");
        state.Country.ShouldBe("FI");
    }

    [Fact]
    public void TryConsume_AcceptsAStateOnlyOnce()
    {
        var protectedState = _protector.Protect("alex-1", "Mock ASPSP", "FI");

        _protector.TryConsume(protectedState).ShouldNotBeNull();
        _protector.TryConsume(protectedState).ShouldBeNull();
    }

    [Fact]
    public void TryConsume_RejectsATamperedState()
    {
        var protectedState = _protector.Protect("alex-1", "Mock ASPSP", "FI");
        var tampered = protectedState[..^2] + (protectedState.EndsWith("AA", StringComparison.Ordinal) ? "BB" : "AA");

        _protector.TryConsume(tampered).ShouldBeNull();
    }

    [Fact]
    public async Task TryConsume_RejectsAnExpiredState()
    {
        var protectedState = _protector.Protect("alex-1", "Mock ASPSP", "FI", TimeSpan.FromMilliseconds(1));
        await Task.Delay(50, TestContext.Current.CancellationToken);

        _protector.TryConsume(protectedState).ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-state")]
    public void TryConsume_RejectsMissingOrGarbageStates(string? value)
    {
        _protector.TryConsume(value).ShouldBeNull();
    }

    [Fact]
    public void TryConsume_RejectsAStateSignedByAnotherKeyRing()
    {
        var foreign = new SpikeStateProtector(new EphemeralDataProtectionProvider());

        _protector.TryConsume(foreign.Protect("alex-1", "Mock ASPSP", "FI")).ShouldBeNull();
    }
}

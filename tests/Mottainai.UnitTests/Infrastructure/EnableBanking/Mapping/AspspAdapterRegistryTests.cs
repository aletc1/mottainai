using Mottainai.Web.Application.Banking;
using Mottainai.Web.Infrastructure.EnableBanking.Adapters;

namespace Mottainai.UnitTests.Infrastructure.EnableBanking.Mapping;

public class AspspAdapterRegistryTests
{
    private readonly AspspAdapterRegistry _registry = new([new MockAspspAdapter()]);

    [Fact]
    public void Resolve_ANamedBank_GetsItsAdapter() =>
        _registry.Resolve(new AspspRef("Mock ASPSP", "ES")).ShouldBeOfType<MockAspspAdapter>();

    [Fact]
    public void Resolve_MatchesIgnoringCase() =>
        _registry.Resolve(new AspspRef("mock aspsp", "es")).ShouldBeOfType<MockAspspAdapter>();

    [Theory]
    [InlineData("Banco de Sabadell", "ES")]
    [InlineData("Mock ASPSP", "FR")]
    public void Resolve_AnyOtherBank_GetsTheDefaultWithNoQuirks(string name, string country)
    {
        var adapter = _registry.Resolve(new AspspRef(name, country));

        adapter.ShouldBeOfType<DefaultAspspAdapter>();
        adapter.Traits.LongestStrategyIsReliable.ShouldBeTrue();
    }

    [Fact]
    public void Resolve_WithoutABank_GetsTheDefault() => _registry.Resolve(null).ShouldBeOfType<DefaultAspspAdapter>();
}

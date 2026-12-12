using Mottainai.Web.Application.Banking;

namespace Mottainai.Web.Infrastructure.EnableBanking.Adapters;

/// <summary>
/// The sandbox's Mock ASPSP (synthetic Danske data). The spike found that <c>strategy=longest</c> answers an empty page with no key while the account holds
/// years of transactions, so an explicit window is needed. Real banks get their own adapter once the production run shows what they do.
/// </summary>
public sealed class MockAspspAdapter : IAspspAdapter
{
    public AspspTraits Traits { get; } = new(LongestStrategyIsReliable: false);

    public bool Matches(AspspRef aspsp) =>
        string.Equals(aspsp.Name, "Mock ASPSP", StringComparison.OrdinalIgnoreCase)
        && string.Equals(aspsp.Country, "ES", StringComparison.OrdinalIgnoreCase);
}

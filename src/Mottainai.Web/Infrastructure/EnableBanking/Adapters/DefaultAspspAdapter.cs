using Mottainai.Web.Application.Banking;

namespace Mottainai.Web.Infrastructure.EnableBanking.Adapters;

/// <summary>A bank with no known quirks: what the generic mapper produces is used as it is.</summary>
public sealed class DefaultAspspAdapter : IAspspAdapter
{
    public bool Matches(AspspRef aspsp) => true;
}

using Mottainai.Web.Application.Banking;

namespace Mottainai.Web.Infrastructure.EnableBanking.Adapters;

/// <summary>Finds the adapter of a bank: the first named adapter that matches, otherwise the default one.</summary>
public sealed class AspspAdapterRegistry(IEnumerable<IAspspAdapter> adapters)
{
    private static readonly DefaultAspspAdapter Default = new();

    private readonly IAspspAdapter[] _adapters = [.. adapters];

    public IAspspAdapter Resolve(AspspRef? aspsp) =>
        aspsp is null ? Default : _adapters.FirstOrDefault(a => a.Matches(aspsp)) ?? Default;
}

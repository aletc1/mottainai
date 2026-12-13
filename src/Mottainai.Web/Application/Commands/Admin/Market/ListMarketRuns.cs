using DispatchR.Abstractions.Send;

namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>The most recent refresh runs, newest first.</summary>
public sealed record ListMarketRuns : IRequest<ListMarketRuns, ValueTask<IReadOnlyList<MarketRunDto>>>
{
    public const int Count = 50;
}

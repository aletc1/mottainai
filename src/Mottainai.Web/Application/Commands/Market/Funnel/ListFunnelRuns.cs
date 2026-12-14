using DispatchR.Abstractions.Send;

namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>The published runs of the screen, newest first.</summary>
public sealed record ListFunnelRuns : IRequest<ListFunnelRuns, ValueTask<IReadOnlyList<FunnelRunDto>>>
{
    public const int Count = 60;
}

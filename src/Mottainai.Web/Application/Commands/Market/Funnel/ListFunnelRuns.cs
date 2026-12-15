using DispatchR.Abstractions.Send;

namespace Mottainai.Web.Application.Commands.Market.Funnel;

/// <summary>The published runs of the screen, newest first, with the latest attempt and the indexes that have members.</summary>
public sealed record ListFunnelRuns : IRequest<ListFunnelRuns, ValueTask<FunnelRunsDto>>
{
    public const int Count = 60;
}

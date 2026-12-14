using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Admin.Market;

/// <summary>The latest runs of the weekly funnel and one of them in detail.</summary>
public sealed record GetFunnelAdmin(Guid? Run) : IRequest<GetFunnelAdmin, ValueTask<Result<FunnelAdminDto>>>
{
    public const int Runs = 12;

    public const int TopPerRegion = 5;
}

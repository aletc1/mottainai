using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Classification;

public sealed class GetNodeSummaryHandler(NodeTotals totals) : IRequestHandler<GetNodeSummary, ValueTask<Result<NodeSummaryDto>>>
{
    public async ValueTask<Result<NodeSummaryDto>> Handle(GetNodeSummary request, CancellationToken cancellationToken) =>
        await totals.SummaryAsync(request.Scope, cancellationToken);
}

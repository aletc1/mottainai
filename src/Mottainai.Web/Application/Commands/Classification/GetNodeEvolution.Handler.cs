using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Classification;

public sealed class GetNodeEvolutionHandler(NodeTotals totals) : IRequestHandler<GetNodeEvolution, ValueTask<Result<NodeEvolutionDto>>>
{
    public async ValueTask<Result<NodeEvolutionDto>> Handle(GetNodeEvolution request, CancellationToken cancellationToken)
    {
        var yearly = request.Granularity?.ToLowerInvariant() switch
        {
            null or "" or "month" => false,
            "year" => true,
            _ => (bool?)null,
        };

        return yearly is null
            ? Result.Fail<NodeEvolutionDto>(ErrorKind.Invalid, "invalid-granularity")
            : await totals.EvolutionAsync(request.Scope, yearly.Value, request.Breakdown, cancellationToken);
    }
}

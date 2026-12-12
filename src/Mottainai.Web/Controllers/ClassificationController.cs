using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Commands.Classification;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Controllers;

/// <summary>Totals by category or tag node. Every member of the family reads them; amounts keep their own currency.</summary>
[ApiController]
[Route("api/classification")]
public sealed class ClassificationController(IMediator mediator) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<IActionResult> Summary(
        [FromQuery] string? tree,
        [FromQuery] Guid? nodeId,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] Guid? holderId,
        [FromQuery] Guid? accountId,
        [FromQuery] bool joint,
        CancellationToken cancellationToken)
    {
        if (!TryKind(tree, out var kind))
        {
            return this.ToProblem(Result.Fail(ErrorKind.Invalid, "invalid-tree"));
        }

        var result = await mediator.Send(new GetNodeSummary(new TotalsScope(kind, nodeId, from, to, holderId, accountId) { JointOnly = joint }), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("evolution")]
    public async Task<IActionResult> Evolution(
        [FromQuery] string? tree,
        [FromQuery] Guid? nodeId,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] string? granularity,
        [FromQuery] bool breakdown,
        [FromQuery] Guid? holderId,
        [FromQuery] Guid? accountId,
        [FromQuery] bool joint,
        CancellationToken cancellationToken)
    {
        if (!TryKind(tree, out var kind))
        {
            return this.ToProblem(Result.Fail(ErrorKind.Invalid, "invalid-tree"));
        }

        var result = await mediator.Send(new GetNodeEvolution(new TotalsScope(kind, nodeId, from, to, holderId, accountId) { JointOnly = joint }, granularity, breakdown), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    private static bool TryKind(string? tree, out TreeKind kind)
    {
        kind = TreeKind.Category;
        return string.IsNullOrEmpty(tree) || (Enum.TryParse(tree, ignoreCase: true, out kind) && Enum.IsDefined(kind));
    }
}

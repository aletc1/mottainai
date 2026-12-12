using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Controllers.Requests;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Controllers;

/// <summary>Change sets: bulk changes to classifications that are proposed, applied and can be undone. Everyone in the family may use them.</summary>
[ApiController]
[Route("api/change-sets")]
public sealed class ChangeSetsController(IMediator mediator) : ControllerBase
{
    private const ChangeOrigin Origin = ChangeOrigin.Ui;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(new ListChangeSets(page, pageSize), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetChangeSet(id), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("{id:guid}/items")]
    public async Task<IActionResult> Items(Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, [FromQuery] string? outcome = null, CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(new GetChangeSetItems(id, page, pageSize, outcome), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost("{id:guid}/apply")]
    public async Task<IActionResult> Apply(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ApplyChangeSet(id, Origin), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost("{id:guid}/undo")]
    public async Task<IActionResult> Undo(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UndoChangeSet(id, Origin), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Proposes a bulk reclassification (by ids or by filter): a draft with its diff, applied in a second call.</summary>
    [HttpPost("reclassify")]
    public async Task<IActionResult> Reclassify([FromBody] ReclassifyRequest request, CancellationToken cancellationToken)
    {
        var change = request.Change?.ToChange();
        var filter = request.Filter?.ToFilter();
        if (change is null || (request.Filter is not null && filter is null))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "invalid-change");
        }

        var result = await mediator.Send(new ProposeReclassification(request.TransactionIds, filter, change, Origin), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>A single manual change: applied at once and recorded as a one-movement change set.</summary>
    [HttpPost("classify/{transactionId:guid}")]
    public async Task<IActionResult> Classify(Guid transactionId, [FromBody] ManualChangeRequest request, CancellationToken cancellationToken)
    {
        var change = request.ToChange();
        if (change is null)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "invalid-change");
        }

        var result = await mediator.Send(new ClassifyTransaction(transactionId, change, Origin), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }
}

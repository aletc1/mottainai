using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.DashboardCards;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Controllers.Requests;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Controllers;

/// <summary>
/// The family's own cards on the home page. Every member reads and edits them (they are shared like every other part of the family's data); the origin is always the UI here, and the same commands serve the MCP
/// server with its own.
/// </summary>
[ApiController]
[Route("api/dashboard/cards")]
public sealed class DashboardCardsController(IMediator mediator) : ControllerBase
{
    private const ChangeOrigin Origin = ChangeOrigin.Ui;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? holder, CancellationToken cancellationToken)
    {
        if (!DashboardScopes.TryParse(from, to, holder, out var scope))
        {
            return this.ToProblem(Result.Fail(ErrorKind.Invalid, "invalid-filter"));
        }

        var result = await mediator.Send(new GetDashboardCards(scope), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SaveDashboardCardRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new CreateDashboardCard(request.Title ?? "", Inputs(request.Rows), Origin, request.ShowAllTime ?? true), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] SaveDashboardCardRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UpdateDashboardCard(id, request.Title, request.Rows is null ? null : Inputs(request.Rows), Origin, request.ShowAllTime), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new DeleteDashboardCard(id, Origin), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    [HttpPut("order")]
    public async Task<IActionResult> Reorder([FromBody] ReorderDashboardCardsRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ReorderDashboardCards(request.Ids ?? [], Origin), cancellationToken);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    private static List<DashboardCardRowInput> Inputs(IReadOnlyList<DashboardCardRowRequest>? rows) =>
        [.. (rows ?? []).Select(r => new DashboardCardRowInput(r.Label ?? "", r.CategoryId, r.TagId, r.Sign))];
}

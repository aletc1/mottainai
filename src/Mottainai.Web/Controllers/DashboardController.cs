using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.Dashboard;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Dashboard;

namespace Mottainai.Web.Controllers;

/// <summary>
/// The totals behind the home page and the spending explorer. Every member of the family reads them; amounts keep their own currency. <c>holder</c> is a member's id (their share of each account) or
/// <c>joint</c> (the accounts with more than one holder, in full); without it, the whole family.
/// </summary>
[ApiController]
[Route("api/dashboard")]
public sealed class DashboardController(IMediator mediator) : ControllerBase
{
    [HttpGet("overview")]
    public async Task<IActionResult> Overview([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? holder, CancellationToken cancellationToken)
    {
        if (!DashboardScopes.TryParse(from, to, holder, out var scope))
        {
            return this.ToProblem(Result.Fail(ErrorKind.Invalid, "invalid-filter"));
        }

        var result = await mediator.Send(new GetDashboardOverview(scope), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("categories")]
    public async Task<IActionResult> Categories([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? holder, [FromQuery] string? nature, CancellationToken cancellationToken)
    {
        if (!DashboardScopes.TryParse(from, to, holder, out var scope) || !NatureFilters.TryParse(nature, out var natureFilter))
        {
            return this.ToProblem(Result.Fail(ErrorKind.Invalid, "invalid-filter"));
        }

        var result = await mediator.Send(new GetCategoryBreakdown(scope, natureFilter), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("flow")]
    public async Task<IActionResult> Flow([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? holder, CancellationToken cancellationToken)
    {
        if (!DashboardScopes.TryParse(from, to, holder, out var scope))
        {
            return this.ToProblem(Result.Fail(ErrorKind.Invalid, "invalid-filter"));
        }

        var result = await mediator.Send(new GetMoneyFlow(scope), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("biggest")]
    public async Task<IActionResult> Biggest([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? holder, CancellationToken cancellationToken)
    {
        if (!DashboardScopes.TryParse(from, to, holder, out var scope))
        {
            return this.ToProblem(Result.Fail(ErrorKind.Invalid, "invalid-filter"));
        }

        var result = await mediator.Send(new GetBiggestMovements(scope), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }
}

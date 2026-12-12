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
        if (!TryScope(from, to, holder, out var scope))
        {
            return this.ToProblem(Result.Fail(ErrorKind.Invalid, "invalid-filter"));
        }

        var result = await mediator.Send(new GetDashboardOverview(scope), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("categories")]
    public async Task<IActionResult> Categories([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? holder, CancellationToken cancellationToken)
    {
        if (!TryScope(from, to, holder, out var scope))
        {
            return this.ToProblem(Result.Fail(ErrorKind.Invalid, "invalid-filter"));
        }

        var result = await mediator.Send(new GetCategoryBreakdown(scope), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    private static bool TryScope(DateOnly? from, DateOnly? to, string? holder, out DashboardScope scope)
    {
        scope = new DashboardScope(from, to, null, false);
        if (string.IsNullOrWhiteSpace(holder))
        {
            return true;
        }

        if (string.Equals(holder, "joint", StringComparison.OrdinalIgnoreCase))
        {
            scope = scope with { JointOnly = true };
            return true;
        }

        if (!Guid.TryParse(holder, out var id))
        {
            return false;
        }

        scope = scope with { HolderUserId = id };
        return true;
    }
}

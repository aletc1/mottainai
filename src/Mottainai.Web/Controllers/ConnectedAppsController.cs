using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.ConnectedApps;

namespace Mottainai.Web.Controllers;

/// <summary>Account → Connected apps: the MCP connections of the signed-in person, and ending them. A person sees and ends only their own.</summary>
[ApiController]
[Route("api/account/connected-apps")]
public sealed class ConnectedAppsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await mediator.Send(new ListConnectedApps(), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost("{id}/revoke")]
    public async Task<IActionResult> Revoke(string id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new RevokeConnectedApp(id), cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }
}

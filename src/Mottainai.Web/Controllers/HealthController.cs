using DispatchR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.Health;

namespace Mottainai.Web.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/health")]
public sealed class HealthController(IMediator mediator) : ControllerBase
{
    /// <summary>Health of the application and its dependencies. Available in every environment.</summary>
    [HttpGet]
    [ProducesResponseType<HealthStatusDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HealthStatusDto>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<HealthStatusDto>> Get(CancellationToken cancellationToken)
    {
        var status = await mediator.Send(new GetHealthStatus(), cancellationToken);

        return status.IsUnhealthy
            ? StatusCode(StatusCodes.Status503ServiceUnavailable, status)
            : Ok(status);
    }
}

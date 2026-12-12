using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.Attention;

namespace Mottainai.Web.Controllers;

/// <summary>What needs a person in the family: any member sees it (everyone sees all of the family's data). Computed, never cached.</summary>
[ApiController]
[Route("api/attention")]
public sealed class AttentionController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) => Ok(await mediator.Send(new GetAttention(), cancellationToken));
}

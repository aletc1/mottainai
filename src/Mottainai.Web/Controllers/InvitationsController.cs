using DispatchR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Commands.Invitations;
using Mottainai.Web.Controllers.Requests;
using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.Web.Controllers;

[ApiController]
[Route("api/invitations")]
[Authorize(Policy = AuthPolicies.Owner)]
public sealed class InvitationsController(IMediator mediator, IOptions<AuthOptions> options) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) => Ok(await mediator.Send(new ListInvitations(), cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateInvitationRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new CreateInvitation(request.Role, request.EmailHint), cancellationToken);
        if (!result.IsSuccess)
        {
            return this.ToProblem(result);
        }

        Response.Headers.CacheControl = "no-store";
        return StatusCode(StatusCodes.Status201Created, InvitationLinks.ToResponse(result.Value!, Request, options.Value));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new RevokeInvitation(id), cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }
}

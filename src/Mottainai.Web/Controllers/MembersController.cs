using DispatchR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.Members;
using Mottainai.Web.Controllers.Requests;
using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.Web.Controllers;

[ApiController]
[Route("api/members")]
public sealed class MembersController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = AuthPolicies.Member)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) => Ok(await mediator.Send(new ListMembers(), cancellationToken));

    [HttpPut("{userId:guid}/role")]
    [Authorize(Policy = AuthPolicies.Owner)]
    public async Task<IActionResult> ChangeRole(Guid userId, [FromBody] ChangeRoleRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ChangeMemberRole(userId, request.Role), cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    [HttpDelete("{userId:guid}")]
    [Authorize(Policy = AuthPolicies.Owner)]
    public async Task<IActionResult> Remove(Guid userId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new RemoveMember(userId), cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }
}

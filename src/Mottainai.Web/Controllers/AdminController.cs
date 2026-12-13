using DispatchR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Commands.Admin;
using Mottainai.Web.Controllers.Requests;
using Mottainai.Web.Controllers.Responses;
using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.Web.Controllers;

/// <summary>The platform administrator creates families. It shows metadata only and never gives access to a family's data.</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Policy = AuthPolicies.PlatformAdmin)]
public sealed class AdminController(IMediator mediator, IOptions<AuthOptions> options) : ControllerBase
{
    [HttpGet("tenants")]
    public async Task<IActionResult> ListTenants(CancellationToken cancellationToken) => Ok(await mediator.Send(new ListTenants(), cancellationToken));

    [HttpPost("tenants")]
    public async Task<IActionResult> CreateFamily([FromBody] CreateFamilyRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new CreateFamily(request.Name ?? string.Empty, request.Owner), cancellationToken);
        if (!result.IsSuccess)
        {
            return this.ToProblem(result);
        }

        Response.Headers.CacheControl = "no-store";
        var family = result.Value!;
        var invitation = family.OwnerInvitation is null ? null : InvitationLinks.ToResponse(family.OwnerInvitation, Request, options.Value);
        return StatusCode(StatusCodes.Status201Created, new CreatedFamilyResponse(family.TenantId, family.Name, invitation));
    }

    [HttpDelete("tenants/{tenantId:guid}/invitations/{invitationId:guid}")]
    public async Task<IActionResult> RevokeInvitation(Guid tenantId, Guid invitationId, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new RevokeOwnerInvitation(tenantId, invitationId), cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }
}

using DispatchR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.Account;
using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.Web.Controllers;

[ApiController]
[Route("api/account")]
[Authorize(Policy = AuthPolicies.Authenticated)]
public sealed class AccountController(IMediator mediator) : ControllerBase
{
    /// <summary>Unlinks a provider, as long as another one remains.</summary>
    [HttpDelete("logins/{provider}")]
    public async Task<IActionResult> Unlink(string provider, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new UnlinkProvider(provider), cancellationToken);
        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }
}

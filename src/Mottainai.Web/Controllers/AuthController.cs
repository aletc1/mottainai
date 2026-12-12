using DispatchR;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Commands.Auth;
using Mottainai.Web.Controllers.Requests;
using Mottainai.Web.Controllers.Responses;
using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.Web.Controllers;

/// <summary>
/// Sign-in endpoints. <c>/auth/callback/{provider}</c> is not here: the OpenID Connect handler answers it inside the authentication middleware.
/// </summary>
[ApiController]
[Route("auth")]
public sealed class AuthController(IMediator mediator, IAntiforgery antiforgery, SignInIntentCookie intents, IAuthenticationSchemeProvider schemes) : ControllerBase
{
    /// <summary>Starts the provider round trip (a top-level navigation). It has no side effect beyond cookies for the round trip; it signs nobody in.</summary>
    [HttpGet("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromQuery] string? provider, [FromQuery] string? returnUrl)
    {
        if (!AuthProviders.IsKnown(provider) || await schemes.GetSchemeAsync(provider!) is null)
        {
            return LocalRedirect("/login?error=provider-unavailable");
        }

        var properties = new AuthenticationProperties { RedirectUri = ReturnUrl.Sanitize(returnUrl) };
        var pending = intents.Consume(HttpContext);
        if (pending is not null)
        {
            properties.Items[SignInIntentCookie.ItemKey] = pending;
        }

        return Challenge(properties, provider!);
    }

    /// <summary>Which sign-in providers this deployment has configured, so the SPA only offers those. Public: it reveals no client id or secret.</summary>
    [HttpGet("providers")]
    [AllowAnonymous]
    public async Task<ActionResult<AvailableProvidersResponse>> Providers()
    {
        var available = new List<string>();
        foreach (var provider in new[] { AuthProviders.Google, AuthProviders.Microsoft })
        {
            if (await schemes.GetSchemeAsync(provider) is not null)
            {
                available.Add(provider);
            }
        }

        Response.Headers.CacheControl = "no-store";
        return new AvailableProvidersResponse(available);
    }

    [HttpGet("csrf")]
    [AllowAnonymous]
    public ActionResult<CsrfTokenResponse> Csrf()
    {
        Response.Headers.CacheControl = "no-store";
        return new CsrfTokenResponse(antiforgery.GetAndStoreTokens(HttpContext).RequestToken!);
    }

    [HttpGet("me")]
    [Authorize(Policy = AuthPolicies.Authenticated)]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await mediator.Send(new GetCurrentSession(), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout()
    {
        // The ticket store deletes the session row, so the cookie is dead server-side too.
        await HttpContext.SignOutAsync(AuthSchemes.Cookie);
        return NoContent();
    }

    [HttpPost("logout-all")]
    [Authorize(Policy = AuthPolicies.Authenticated)]
    public async Task<IActionResult> LogoutAll(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new SignOutEverywhere(), cancellationToken);
        await HttpContext.SignOutAsync(AuthSchemes.Cookie);

        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    /// <summary>Checks an invitation token from the link (sent in the body, never in a URL) and, if it is good, remembers it for the sign-in that follows.</summary>
    [HttpPost("invitation")]
    [AllowAnonymous]
    public async Task<IActionResult> Invitation([FromBody] InvitationTokenRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new PreviewInvitation(request.Token ?? string.Empty), cancellationToken);
        if (!result.IsSuccess)
        {
            return this.ToProblem(result);
        }

        intents.WriteInvitation(HttpContext, request.Token!);
        return Ok(result.Value);
    }

    /// <summary>Asks to link a second provider to the signed-in account; the next <c>/auth/login</c> carries the request through the provider.</summary>
    [HttpPost("link")]
    [Authorize(Policy = AuthPolicies.Authenticated)]
    public IActionResult Link([FromBody] LinkProviderRequest request, [FromServices] ICurrentUser current)
    {
        if (!AuthProviders.IsKnown(request.Provider) || current.UserId is not { } userId)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "unknown-provider");
        }

        intents.WriteLink(HttpContext, userId);
        return NoContent();
    }
}

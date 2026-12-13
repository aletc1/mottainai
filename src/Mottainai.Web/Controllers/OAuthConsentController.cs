using DispatchR;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Commands.OAuth;
using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.Web.Controllers;

/// <summary>
/// The consent screen's API (ADR 0015). It lives under <c>/api</c> on purpose: a person's cookie session, plus the three CSRF layers (Origin, the custom header
/// and the antiforgery token) that every state change of the SPA already passes. The ticket goes to the browser as a cookie; the SPA only learns where to go next.
/// </summary>
[ApiController]
[Route("api/oauth/consent")]
public sealed class OAuthConsentController(IMediator mediator, ConsentTicketCookie ticketCookie) : ControllerBase
{
    public sealed record ConsentRequest(string? Request, IReadOnlyList<string>? Scopes);

    [HttpGet]
    public async Task<IActionResult> Context([FromQuery] string? request, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await mediator.Send(new GetConsentContext(request ?? string.Empty), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost("approve")]
    public async Task<IActionResult> Approve([FromBody] ConsentRequest body, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await mediator.Send(new ApproveConsent(body.Request ?? string.Empty, body.Scopes ?? []), cancellationToken);
        if (!result.IsSuccess)
        {
            return this.ToProblem(result);
        }

        ticketCookie.Append(Response, result.Value!.Ticket);
        return Ok(new { redirect = result.Value.Redirect });
    }

    [HttpPost("deny")]
    public async Task<IActionResult> Deny([FromBody] ConsentRequest body, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        var result = await mediator.Send(new DenyConsent(body.Request ?? string.Empty), cancellationToken);
        return result.IsSuccess ? Ok(new { redirect = result.Value!.Redirect }) : this.ToProblem(result);
    }
}

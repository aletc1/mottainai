using DispatchR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Commands.BankConnections;

namespace Mottainai.Web.Controllers;

/// <summary>
/// Where the bank sends the person back (<c>https://localhost:7443/banking/callback</c> locally, the public origin in Azure; registered by hand in Enable Banking). It answers a redirect to the SPA
/// and never a page with data. It carries the one-time authorisation code and the <c>state</c> in its query string: request logs are off and the trace tag <c>url.query</c> is redacted for this path.
/// <para>
/// It is anonymous on purpose (a person whose browser has no session must not get a 401 here), but it only does anything for a signed-in person: the session cookie is <c>SameSite=Lax</c>, which is sent
/// on this top-level redirect from another site, and the state must belong to that same person. A browser with no session (the bank's app opened its own browser) is sent to the SPA with the code and the
/// state in the URL <b>fragment</b>, which no server or log ever sees; the SPA posts them once the person has signed in. A GET with effects needs a defence against forged requests: the state is it.
/// </para>
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("banking/callback")]
public sealed class BankingCallbackController(IMediator mediator, IBankingSettings settings) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? code, [FromQuery] string? state, [FromQuery] string? error, CancellationToken cancellationToken)
    {
        // The code and the state must not leak through the Referer of whatever page loads next.
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";

        if (User.Identity?.IsAuthenticated != true || User.FindFirst(Infrastructure.Authentication.AuthClaims.TenantId) is null)
        {
            var fragment = $"state={Uri.EscapeDataString(state ?? "")}&code={Uri.EscapeDataString(code ?? "")}&error={Uri.EscapeDataString(error is null ? "" : "bank")}";

            return Redirect($"{settings.AppOrigin}/banks/finish#{fragment}");
        }

        var result = await mediator.Send(new CompleteBankConnection(code, state, error), cancellationToken);

        // Only our own technical codes reach the address bar, never anything the bank or the request said.
        return Redirect(result.IsSuccess
            ? $"{settings.AppOrigin}/banks/{result.Value!.ConnectionId}"
            : $"{settings.AppOrigin}/banks?error={result.Code!.Replace('-', '_')}");
    }
}

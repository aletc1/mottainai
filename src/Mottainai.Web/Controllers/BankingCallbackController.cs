using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Spike.EnableBanking;
using Mottainai.Web.Views;

namespace Mottainai.Web.Controllers;

/// <summary>
/// Redirect target registered in Enable Banking (<c>https://localhost:7443/banking/callback</c>). During the S1b spike it
/// completes the session and downloads the data (Development only); S6 replaces it with the real flow.
/// </summary>
[ApiController]
[AllowAnonymous] // the Development-only spike: 404 elsewhere, and not part of the sign-in
[Route("banking/callback")]
[DevelopmentOnly]
public sealed class BankingCallbackController(SpikeCallbackHandler handler) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? code, [FromQuery] string? state, [FromQuery] string? error)
    {
        var result = await handler.HandleAsync(Request, code, state, error);

        Response.Headers.CacheControl = "no-store";

        return new ContentResult
        {
            StatusCode = result.StatusCode,
            ContentType = "text/html",
            Content = BankingCallbackPage.Render(result.Rows),
        };
    }
}

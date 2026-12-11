using Microsoft.AspNetCore.Mvc;
using Mottainai.Web.Views;

namespace Mottainai.Web.Controllers;

/// <summary>
/// Redirect target registered in Enable Banking (<c>https://localhost:7443/banking/callback</c>).
/// Placeholder until S1b/S6: in Development it only shows what it received; elsewhere it does not exist.
/// </summary>
[ApiController]
[Route("banking/callback")]
public sealed partial class BankingCallbackController(
    IWebHostEnvironment environment,
    ILogger<BankingCallbackController> logger) : ControllerBase
{
    [HttpGet]
    public IActionResult Get([FromQuery] string? code, [FromQuery] string? state, [FromQuery] string? error)
    {
        // Mapped in every environment on purpose: otherwise the SPA fallback would answer 200 with index.html.
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        LogCallbackReceived(logger, code, state, error);

        Response.Headers.CacheControl = "no-store";

        return Content(BankingCallbackPage.Render(code, state, error), "text/html");
    }

    // Development only (guarded above): these are bank authorisation parameters, not financial data.
    [LoggerMessage(Level = LogLevel.Information, Message = "Banking callback received. code={Code} state={State} error={Error}")]
    private static partial void LogCallbackReceived(ILogger logger, string? code, string? state, string? error);
}

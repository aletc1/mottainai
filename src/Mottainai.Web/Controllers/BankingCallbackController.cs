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

        var loggedCode = Abbreviate(code);
        var loggedState = Abbreviate(state);
        LogCallbackReceived(logger, loggedCode, loggedState, error);

        Response.Headers.CacheControl = "no-store";

        return Content(BankingCallbackPage.Render(code, state, error), "text/html");
    }

    // The authorisation code and the state are credential-like, and the formatted message also goes to the OTLP exporter,
    // so logs carry only a short prefix. The full values are shown on the page, which is what the developer needs.
    private static string? Abbreviate(string? value) =>
        string.IsNullOrEmpty(value) ? null : value.Length <= 6 ? "***" : $"{value[..6]}… ({value.Length} chars)";

    // Development only (guarded above).
    [LoggerMessage(Level = LogLevel.Information, Message = "Banking callback received. code={Code} state={State} error={Error}")]
    private static partial void LogCallbackReceived(ILogger logger, string? code, string? state, string? error);
}

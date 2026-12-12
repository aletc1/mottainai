using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Infrastructure.EnableBanking;
using Mottainai.Web.Infrastructure.EnableBanking.Models;

namespace Mottainai.Web.Spike.EnableBanking;

/// <summary>Development-only endpoints to drive the Enable Banking spike from a browser. Output is counts and codes only.</summary>
[ApiController]
[AllowAnonymous] // Development only: DevelopmentOnly answers 404 elsewhere
[Route("dev/eb")]
[DevelopmentOnly]
public sealed class DevEnableBankingController(
    EnableBankingClient client,
    IOptions<EnableBankingOptions> appOptions,
    IOptions<SpikeOptions> spikeOptions,
    SpikeStateProtector stateProtector,
    SpikeSessionStore sessionStore,
    SpikeDumper dumper,
    SpikeCallbackHandler callbackHandler) : ControllerBase
{
    // Known ASPSP fields; anything else is reported by name so hints about cards or account types are not missed.
    private static readonly HashSet<string> KnownAspspFields =
    [
        "name", "country", "logo", "psu_types", "auth_methods", "maximum_consent_validity", "sandbox", "beta", "bic",
        "required_psu_headers", "payments", "group",
    ];

    /// <summary>Configured applications and what <c>GET /application</c> says about each.</summary>
    [HttpGet("apps")]
    public async Task<IActionResult> Apps(CancellationToken ct)
    {
        var result = new List<object>();
        foreach (var app in appOptions.Value.Apps)
        {
            try
            {
                var application = JsonNode.Parse(await client.GetApplicationAsync(app.ToConnector(), ct));
                result.Add(new { app.Name, app.AppId, Environment = app.Environment.ToString(), application });
            }
            catch (BankProviderException exception)
            {
                result.Add(new { app.Name, app.AppId, Environment = app.Environment.ToString(), error = Describe(exception) });
            }
        }

        return Ok(result);
    }

    /// <summary>The banks of a country with their consent validity, PSU types and any extra fields the API sends.</summary>
    [HttpGet("aspsps")]
    public async Task<IActionResult> Aspsps([FromQuery] string app, [FromQuery] string country = "ES", CancellationToken ct = default)
    {
        if (appOptions.Value.Find(app) is not { } selected)
        {
            return UnknownApp(app);
        }

        try
        {
            var banks = new JsonArray();
            var root = JsonNode.Parse(await client.GetAspspsAsync(selected.ToConnector(), country, ct));
            foreach (var bank in root?["aspsps"]?.AsArray() ?? [])
            {
                var seconds = bank?["maximum_consent_validity"]?.GetValue<int>();
                banks.Add(new JsonObject
                {
                    ["name"] = bank?["name"]?.DeepClone(),
                    ["country"] = bank?["country"]?.DeepClone(),
                    ["maximum_consent_validity_seconds"] = seconds,
                    ["maximum_consent_validity_days"] = seconds / 86400,
                    ["psu_types"] = bank?["psu_types"]?.DeepClone(),
                    ["auth_methods"] = bank?["auth_methods"]?.DeepClone(),
                    ["required_psu_headers"] = bank?["required_psu_headers"]?.DeepClone(),
                    ["beta"] = bank?["beta"]?.DeepClone(),
                    ["sandbox"] = bank?["sandbox"]?.DeepClone(),
                    ["extra_fields"] = new JsonArray((bank?.AsObject().Select(p => p.Key).Where(k => !KnownAspspFields.Contains(k)) ?? []).Select(k => (JsonNode?)k).ToArray()),
                });
            }

            return Ok(banks);
        }
        catch (BankProviderException exception)
        {
            return StatusCode(StatusCodes.Status502BadGateway, Describe(exception));
        }
    }

    /// <summary>Starts an authorisation and redirects the browser to the bank.</summary>
    [HttpGet("connect")]
    public async Task<IActionResult> Connect(
        [FromQuery] string app, [FromQuery] string aspsp, [FromQuery] string country = "ES", [FromQuery] string psuType = "personal", CancellationToken ct = default)
    {
        if (appOptions.Value.Find(app) is not { } selected)
        {
            return UnknownApp(app);
        }

        try
        {
            var banks = EnableBankingJson.Deserialize<AspspsResponse>(await client.GetAspspsAsync(selected.ToConnector(), country, ct));
            var bank = banks.Aspsps.FirstOrDefault(b => string.Equals(b.Name, aspsp, StringComparison.Ordinal));
            if (bank is null)
            {
                return NotFound(new { error = $"No bank named '{aspsp}' in {country} for app '{app}'. See /dev/eb/aspsps." });
            }

            // Ask for the longest consent the bank allows (minus a margin so rounding cannot push it over the limit).
            var validity = TimeSpan.FromSeconds(bank.MaximumConsentValidity ?? 90 * 86400) - TimeSpan.FromMinutes(5);
            var state = stateProtector.Protect(app, bank.Name, bank.Country);
            var request = new AuthRequest(
                new AuthAccess(DateTimeOffset.UtcNow + validity), new AuthAspsp(bank.Name, bank.Country), state, spikeOptions.Value.RedirectUrl, psuType);
            var auth = EnableBankingJson.Deserialize<AuthResponse>(await client.StartAuthorisationAsync(new BankCall(selected.ToConnector()), request, ct));

            return Redirect(auth.Url);
        }
        catch (BankProviderException exception)
        {
            return StatusCode(StatusCodes.Status502BadGateway, Describe(exception));
        }
    }

    /// <summary>
    /// Every saved session with its status and a live probe. The probe is a real data call: a bank can invalidate a token
    /// (Redsys allows one active authentication per user) while Enable Banking still reports the session as AUTHORIZED.
    /// </summary>
    [HttpGet("sessions")]
    public async Task<IActionResult> Sessions(CancellationToken ct)
    {
        var result = new List<object>();
        foreach (var entry in sessionStore.List())
        {
            if (appOptions.Value.Find(entry.App) is not { } app)
            {
                result.Add(new { entry.App, entry.Aspsp, entry.SessionId, error = "app is no longer configured" });
                continue;
            }

            var status = await Attempt(async () => EnableBankingJson.Deserialize<SessionStatusResponse>(await client.GetSessionAsync(new BankCall(app.ToConnector()), entry.SessionId, ct)).Status);
            var probe = entry.AccountUids.Count == 0
                ? "no accounts"
                : await Attempt(async () =>
                {
                    await client.GetBalancesAsync(new BankCall(app.ToConnector(), null, callbackHandler.BuildPsuHeaders(Request)), entry.AccountUids[0], ct);

                    return "200";
                });
            var dumps = Directory.GetDirectories(entry.Directory, "dump-*").Length;

            result.Add(new { entry.App, entry.Aspsp, saved = Path.GetFileName(entry.Directory), entry.SessionId, accounts = entry.AccountUids.Count, dumps, status, balancesProbe = probe });
        }

        return Ok(result);
    }

    /// <summary>
    /// Re-runs the download for a saved session without a new bank authorisation. <c>dateFrom</c> (yyyy-MM-dd) skips the
    /// "longest" strategy and asks for that explicit window instead.
    /// </summary>
    [HttpGet("dump")]
    public async Task<IActionResult> Dump([FromQuery] string session, [FromQuery] DateOnly? dateFrom, CancellationToken ct)
    {
        var entry = sessionStore.List().FirstOrDefault(s => string.Equals(s.SessionId, session, StringComparison.Ordinal));
        if (entry is null || appOptions.Value.Find(entry.App) is not { } app)
        {
            return NotFound(new { error = "Unknown session. See /dev/eb/sessions." });
        }

        var saved = EnableBankingJson.Deserialize<SessionResponse>(await System.IO.File.ReadAllBytesAsync(Path.Combine(entry.Directory, "session.json"), ct));
        // Not the request token: closing the tab must not abort a download inside the short full-history window.
        var result = await dumper.DumpAsync(app, entry.Directory, saved, callbackHandler.BuildPsuHeaders(Request), CancellationToken.None, dateFrom);

        return Ok(new
        {
            saved = Path.GetRelativePath(spikeOptions.Value.DataPath!, result.Directory),
            accounts = result.Accounts,
            errors = result.Errors,
        });
    }

    private static async Task<string> Attempt(Func<Task<string>> action)
    {
        try
        {
            return await action();
        }
        catch (BankProviderException exception)
        {
            return Describe(exception);
        }
        catch (Exception exception) when (exception is not OperationCanceledException { CancellationToken.IsCancellationRequested: true })
        {
            // Timeouts and open circuits are Polly exceptions, not HttpRequestException: report the type, never the message.
            return exception.GetType().Name;
        }
    }

    private static string Describe(BankProviderException exception) =>
        $"{exception.Details.HttpStatus} {exception.Details.ProviderErrorCode ?? exception.Reason ?? "(no error code)"}";

    private NotFoundObjectResult UnknownApp(string app) =>
        NotFound(new { error = $"Unknown app '{app}'. Configured: {string.Join(", ", appOptions.Value.Apps.Select(a => a.Name))}" });
}

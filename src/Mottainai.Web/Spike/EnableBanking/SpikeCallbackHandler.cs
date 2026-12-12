using System.Globalization;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Infrastructure.EnableBanking;
using Mottainai.Web.Infrastructure.EnableBanking.Models;

namespace Mottainai.Web.Spike.EnableBanking;

/// <summary>
/// The spike version of the bank redirect: validate the signed state, exchange the code for a session, save the session
/// JSON and immediately download everything. The download is not tied to the request's cancellation token, so closing
/// the tab does not abort it.
/// </summary>
public sealed partial class SpikeCallbackHandler(
    SpikeStateProtector stateProtector,
    SpikeSessionStore sessionStore,
    SpikeDumper dumper,
    EnableBankingClient client,
    IOptions<EnableBankingOptions> appOptions,
    IOptions<SpikeOptions> spikeOptions,
    ILogger<SpikeCallbackHandler> logger)
{
    public async Task<SpikeCallbackResult> HandleAsync(HttpRequest request, string? code, string? state, string? error)
    {
        var rows = new List<KeyValuePair<string, string>>();
        if (!string.IsNullOrEmpty(error))
        {
            rows.Add(new("bank error", error));
        }

        var verified = stateProtector.TryConsume(state);
        var app = appOptions.Value.Find(verified?.App);
        if (verified is null || app is null)
        {
            rows.Add(new("result", "Invalid, expired or already used state. Start again from /dev/eb/connect."));

            return new SpikeCallbackResult(StatusCodes.Status400BadRequest, rows);
        }

        if (string.IsNullOrEmpty(code))
        {
            rows.Add(new("result", "The bank did not return an authorisation code."));

            return new SpikeCallbackResult(StatusCodes.Status400BadRequest, rows);
        }

        byte[] sessionJson;
        try
        {
            // Not request.HttpContext.RequestAborted: the single-use code must not be wasted if the tab is closed.
            sessionJson = await client.CreateSessionAsync(new BankCall(app.ToConnector()), code, CancellationToken.None);
        }
        catch (BankProviderException exception)
        {
            rows.Add(new("result", "POST /sessions failed"));
            rows.Add(new("http status", exception.Details.HttpStatus?.ToString(CultureInfo.InvariantCulture) ?? "(none)"));
            rows.Add(new("error code", exception.Details.ProviderErrorCode ?? exception.Reason ?? "(none)"));

            return new SpikeCallbackResult(StatusCodes.Status502BadGateway, rows);
        }

        // Saved before anything else can fail: the code is single-use, and a dump that fails can be re-run from this file.
        var sessionDirectory = await sessionStore.SaveAsync(app.Name, verified.Aspsp, sessionJson, CancellationToken.None);
        var session = EnableBankingJson.Deserialize<SessionResponse>(sessionJson);
        LogSessionSaved(logger, session.SessionId, session.Accounts.Count);

        rows.Add(new("app", app.Name));
        rows.Add(new("bank", verified.Aspsp));
        rows.Add(new("session id", session.SessionId));
        rows.Add(new("accounts in the session", session.Accounts.Count.ToString(CultureInfo.InvariantCulture)));

        var result = await dumper.DumpAsync(app, sessionDirectory, session, BuildPsuHeaders(request), CancellationToken.None);
        foreach (var account in result.Accounts)
        {
            rows.Add(new(account.Label, $"{account.Transactions} transactions in {account.TransactionPages} page(s){(account.UsedFallback ? ", fallback window" : "")}"));
        }

        rows.Add(new("errors by code", result.Errors.Count == 0 ? "none" : string.Join(", ", result.Errors.Select(e => $"{e.Key} x{e.Value}"))));
        rows.Add(new("saved under", Path.GetRelativePath(spikeOptions.Value.DataPath!, result.Directory)));

        return new SpikeCallbackResult(StatusCodes.Status200OK, rows);
    }

    /// <summary>The user is present at the callback, so their request headers are sent (that also lifts background limits).</summary>
    public PsuContext BuildPsuHeaders(HttpRequest request)
    {
        var remote = request.HttpContext.Connection.RemoteIpAddress;
        var ip = spikeOptions.Value.PsuIpAddress ?? (remote is null || System.Net.IPAddress.IsLoopback(remote) ? "127.0.0.1" : remote.ToString());

        return new PsuContext(ip, request.Headers.UserAgent.ToString(), AcceptLanguage: request.Headers.AcceptLanguage.ToString());
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Spike session saved. session={SessionId} accounts={Accounts}")]
    private static partial void LogSessionSaved(ILogger logger, string sessionId, int accounts);
}

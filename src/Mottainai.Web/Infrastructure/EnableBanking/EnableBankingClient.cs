using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Mottainai.Web.Infrastructure.EnableBanking.Models;

namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>
/// Typed client for the Enable Banking AIS API. Every method returns the <b>raw response body</b>: callers decide what to
/// deserialize with <see cref="EnableBankingJson.Deserialize{T}"/>, so fields the models do not know about are not lost
/// (the spike dumps exactly those). A non-success status becomes an <see cref="EnableBankingException"/>.
/// </summary>
public sealed class EnableBankingClient(HttpClient http, EnableBankingJwtFactory jwt)
{
    public Task<byte[]> GetApplicationAsync(EnableBankingAppOptions app, CancellationToken ct) =>
        SendAsync(app, HttpMethod.Get, "application", content: null, psu: null, ct);

    public Task<byte[]> GetAspspsAsync(EnableBankingAppOptions app, string country, CancellationToken ct) =>
        SendAsync(app, HttpMethod.Get, $"aspsps?country={Uri.EscapeDataString(country)}", content: null, psu: null, ct);

    public Task<byte[]> StartAuthorisationAsync(EnableBankingAppOptions app, AuthRequest request, CancellationToken ct) =>
        SendAsync(app, HttpMethod.Post, "auth", JsonContent.Create(request, options: EnableBankingJson.Options), psu: null, ct);

    /// <summary>Exchanges the single-use code of the bank redirect for a session. Never retried.</summary>
    public Task<byte[]> CreateSessionAsync(EnableBankingAppOptions app, string code, CancellationToken ct) =>
        SendAsync(app, HttpMethod.Post, "sessions", JsonContent.Create(new { code }, options: EnableBankingJson.Options), psu: null, ct);

    public Task<byte[]> GetSessionAsync(EnableBankingAppOptions app, string sessionId, CancellationToken ct) =>
        SendAsync(app, HttpMethod.Get, $"sessions/{Uri.EscapeDataString(sessionId)}", content: null, psu: null, ct);

    public Task<byte[]> GetAccountDetailsAsync(EnableBankingAppOptions app, string accountUid, PsuHeaders? psu, CancellationToken ct) =>
        SendAsync(app, HttpMethod.Get, $"accounts/{Uri.EscapeDataString(accountUid)}/details", content: null, psu, ct);

    public Task<byte[]> GetBalancesAsync(EnableBankingAppOptions app, string accountUid, PsuHeaders? psu, CancellationToken ct) =>
        SendAsync(app, HttpMethod.Get, $"accounts/{Uri.EscapeDataString(accountUid)}/balances", content: null, psu, ct);

    public Task<byte[]> GetTransactionsAsync(
        EnableBankingAppOptions app, string accountUid, TransactionsQuery query, PsuHeaders? psu, CancellationToken ct)
    {
        var parameters = new List<string>();
        AddParameter(parameters, "date_from", query.DateFrom?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        AddParameter(parameters, "date_to", query.DateTo?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        AddParameter(parameters, "strategy", query.Strategy);
        AddParameter(parameters, "transaction_status", query.Status);
        AddParameter(parameters, "continuation_key", query.ContinuationKey);

        var path = $"accounts/{Uri.EscapeDataString(accountUid)}/transactions";
        if (parameters.Count > 0)
        {
            path += "?" + string.Join('&', parameters);
        }

        return SendAsync(app, HttpMethod.Get, path, content: null, psu, ct);
    }

    private static void AddParameter(List<string> parameters, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            parameters.Add($"{name}={Uri.EscapeDataString(value)}");
        }
    }

    private async Task<byte[]> SendAsync(
        EnableBankingAppOptions app, HttpMethod method, string path, HttpContent? content, PsuHeaders? psu, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwt.Create(app));
        AddHeader(request, "Psu-Ip-Address", psu?.IpAddress);
        AddHeader(request, "Psu-User-Agent", psu?.UserAgent);
        AddHeader(request, "Psu-Accept-Language", psu?.AcceptLanguage);

        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsByteArrayAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            throw new EnableBankingException(response.StatusCode, ReadErrorCode(body));
        }

        return body;
    }

    private static void AddHeader(HttpRequestMessage request, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }
    }

    private static string? ReadErrorCode(byte[] body)
    {
        try
        {
            return EnableBankingJson.Deserialize<ErrorResponse>(body).Error;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

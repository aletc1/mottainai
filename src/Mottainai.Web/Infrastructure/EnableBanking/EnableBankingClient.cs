using System.Globalization;
using System.Net.Http.Headers;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;
using Mottainai.Web.Infrastructure.EnableBanking.Models;
using Polly.Timeout;

namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>
/// Typed client for the Enable Banking AIS API. Every method returns the <b>raw response body</b>: callers decide what to deserialize, so fields the models do
/// not know about are not lost. A non-success status becomes a <see cref="BankProviderException"/> (see <see cref="EnableBankingErrorMapper"/>), and so does a
/// transport failure; caller cancellation stays an <see cref="OperationCanceledException"/>. <c>POST /auth</c>, <c>POST /sessions</c> and <c>DELETE</c> are never retried.
/// </summary>
public sealed class EnableBankingClient(HttpClient http, EnableBankingJwtProvider jwt, TimeProvider clock)
{
    public Task<byte[]> GetApplicationAsync(BankConnector connector, CancellationToken ct) =>
        SendAsync(new BankCall(connector), "application", HttpMethod.Get, "application", content: null, sendPsu: false, ct);

    public Task<byte[]> GetAspspsAsync(BankConnector connector, string country, CancellationToken ct) =>
        SendAsync(new BankCall(connector), "aspsps", HttpMethod.Get, $"aspsps?country={Uri.EscapeDataString(country)}", content: null, sendPsu: false, ct);

    public Task<byte[]> StartAuthorisationAsync(BankCall context, AuthRequest request, CancellationToken ct) =>
        SendAsync(context, "auth", HttpMethod.Post, "auth", JsonContent.Create(request, options: EnableBankingJson.Options), sendPsu: false, ct);

    /// <summary>Exchanges the single-use code of the bank redirect for a session. Never retried.</summary>
    public Task<byte[]> CreateSessionAsync(BankCall context, string code, CancellationToken ct) =>
        SendAsync(context, "sessions.create", HttpMethod.Post, "sessions", JsonContent.Create(new { code }, options: EnableBankingJson.Options), sendPsu: false, ct);

    public Task<byte[]> GetSessionAsync(BankCall context, string sessionId, CancellationToken ct) =>
        SendAsync(context, "sessions.get", HttpMethod.Get, $"sessions/{Uri.EscapeDataString(sessionId)}", content: null, sendPsu: false, ct);

    public Task<byte[]> DeleteSessionAsync(BankCall context, string sessionId, CancellationToken ct) =>
        SendAsync(context, "sessions.delete", HttpMethod.Delete, $"sessions/{Uri.EscapeDataString(sessionId)}", content: null, sendPsu: true, ct);

    public Task<byte[]> GetAccountDetailsAsync(BankCall context, string accountUid, CancellationToken ct) =>
        SendAsync(context, "details", HttpMethod.Get, $"accounts/{Uri.EscapeDataString(accountUid)}/details", content: null, sendPsu: true, ct);

    public Task<byte[]> GetBalancesAsync(BankCall context, string accountUid, CancellationToken ct) =>
        SendAsync(context, "balances", HttpMethod.Get, $"accounts/{Uri.EscapeDataString(accountUid)}/balances", content: null, sendPsu: true, ct);

    public Task<byte[]> GetTransactionsAsync(BankCall context, string accountUid, TransactionsRequest query, CancellationToken ct)
    {
        var parameters = new List<string>();
        AddParameter(parameters, "date_from", query.DateFrom?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        AddParameter(parameters, "date_to", query.DateTo?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        AddParameter(parameters, "strategy", query.Strategy == TransactionsStrategy.Longest ? "longest" : null);
        AddParameter(parameters, "transaction_status", query.Status switch
        {
            BankTransactionStatusFilter.Booked => "BOOK",
            BankTransactionStatusFilter.Pending => "PDNG",
            _ => null,
        });
        AddParameter(parameters, "continuation_key", query.ContinuationKey);

        var path = $"accounts/{Uri.EscapeDataString(accountUid)}/transactions";
        if (parameters.Count > 0)
        {
            path += "?" + string.Join('&', parameters);
        }

        return SendAsync(context, "transactions", HttpMethod.Get, path, content: null, sendPsu: true, ct);
    }

    private static void AddParameter(List<string> parameters, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            parameters.Add($"{name}={Uri.EscapeDataString(value)}");
        }
    }

    private async Task<byte[]> SendAsync(
        BankCall context, string operation, HttpMethod method, string path, HttpContent? content, bool sendPsu, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path) { Content = content };
        request.Options.Set(EnableBankingRequestOptions.Operation, operation);
        if (context.Aspsp is not null)
        {
            request.Options.Set(EnableBankingRequestOptions.Aspsp, context.Aspsp);
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await jwt.GetTokenAsync(context.Connector, ct));
        if (sendPsu && context.Psu is { } psu)
        {
            AddPsuHeaders(request, psu);
        }

        try
        {
            using var response = await http.SendAsync(request, ct);
            var body = await response.Content.ReadAsByteArrayAsync(ct);
            if (response.IsSuccessStatusCode)
            {
                return body;
            }

            response.Headers.TryGetValues("X-Request-Id", out var ids);

            throw EnableBankingErrorMapper.Map(operation, context.Aspsp, response.StatusCode, body, ids?.FirstOrDefault(), RetryAfter.From(response, clock.GetUtcNow()));
        }
        catch (Exception exception) when (exception is HttpRequestException or TimeoutRejectedException or TimeoutException
            || (exception is OperationCanceledException && !ct.IsCancellationRequested))
        {
            // Timeouts surface as Polly or cancellation exceptions, not as HttpRequestException: the bank did not answer, whatever the type.
            throw new AspspUnavailableException(new BankErrorDetails(operation, Aspsp: context.Aspsp), $"TRANSPORT:{exception.GetType().Name}", exception);
        }
    }

    private static void AddPsuHeaders(HttpRequestMessage request, PsuContext psu)
    {
        AddHeader(request, "Psu-Ip-Address", psu.IpAddress);
        AddHeader(request, "Psu-User-Agent", psu.UserAgent);
        AddHeader(request, "Psu-Referer", psu.Referer);
        AddHeader(request, "Psu-Accept", psu.Accept);
        AddHeader(request, "Psu-Accept-Charset", psu.AcceptCharset);
        AddHeader(request, "Psu-Accept-Encoding", psu.AcceptEncoding);
        AddHeader(request, "Psu-Accept-Language", psu.AcceptLanguage);
        AddHeader(request, "Psu-Geo-Location", psu.GeoLocation);
    }

    private static void AddHeader(HttpRequestMessage request, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }
    }
}

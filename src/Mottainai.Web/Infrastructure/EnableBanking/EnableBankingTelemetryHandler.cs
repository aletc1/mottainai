using System.Diagnostics;
namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>
/// The only log line of an Enable Banking call: endpoint name, status, duration, bank and request id. It sits outside the resilience pipeline, so it reports
/// the outcome of the whole call. Never logged: URLs and query strings (they carry dates and continuation keys), bodies, IBANs, names, amounts, remittance
/// text, authorisation codes or tokens. The default HttpClient logging is removed for this client because it prints the URL.
/// </summary>
public sealed partial class EnableBankingTelemetryHandler(ILogger<EnableBankingTelemetryHandler> logger) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Options.TryGetValue(EnableBankingRequestOptions.Operation, out var operation);
        request.Options.TryGetValue(EnableBankingRequestOptions.Aspsp, out var aspsp);
        var bank = aspsp is null ? "-" : $"{aspsp.Name}/{aspsp.Country}";
        var started = Stopwatch.GetTimestamp();

        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            response.Headers.TryGetValues("X-Request-Id", out var ids);
            var requestId = ids?.FirstOrDefault() ?? "-";
            var elapsedMs = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            LogCall(logger, operation ?? "-", (int)response.StatusCode, elapsedMs, bank, requestId);

            return response;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // A caller that gave up (a closed page, a host shutting down) is not a bank failure and must not look like one in the alerts.
            // The type only: the message of a transport error can name hosts and, for a bad request, parts of the URL.
            LogFailed(logger, operation ?? "-", exception.GetType().Name, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds, bank);
            throw;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Enable Banking call. operation={Operation} status={Status} durationMs={DurationMs} aspsp={Aspsp} requestId={RequestId}")]
    private static partial void LogCall(ILogger logger, string operation, int status, long durationMs, string aspsp, string requestId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Enable Banking call failed. operation={Operation} failure={Failure} durationMs={DurationMs} aspsp={Aspsp}")]
    private static partial void LogFailed(ILogger logger, string operation, string failure, long durationMs, string aspsp);
}

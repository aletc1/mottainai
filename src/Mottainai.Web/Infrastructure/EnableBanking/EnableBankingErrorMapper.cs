using System.Net;
using System.Text.Json;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Errors;

namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>
/// The one place where an Enable Banking error becomes a domain exception (table in docs/enable-banking-client.md). The <c>error</c> code decides when there is
/// one; the spike showed that some errors have none (a wrong application id is a bare 403, a wrong signature a bare 401), so the HTTP status decides then.
/// The response <c>message</c> and <c>detail</c> are never read: they can echo bank data.
/// </summary>
public static class EnableBankingErrorMapper
{
    public static BankProviderException Map(
        string operation, AspspRef? aspsp, HttpStatusCode status, ReadOnlySpan<byte> body, string? requestId, TimeSpan? retryAfter)
    {
        var code = ReadErrorCode(body);
        var details = new BankErrorDetails(operation, (int)status, code, requestId, aspsp);

        return code switch
        {
            "EXPIRED_SESSION" => new SessionExpiredException(details),
            "REVOKED_SESSION" or "CLOSED_SESSION" => new SessionRevokedException(details),
            "SESSION_DOES_NOT_EXIST" or "WRONG_SESSION_STATUS" or "ACCESS_DENIED" or "ASPSP_ACCOUNT_NOT_ACCESSIBLE" or "ACCOUNT_DOES_NOT_EXIST"
                or "INVALID_ACCOUNT_ID" or "ASPSP_PSU_ACTION_REQUIRED" or "NO_ACCOUNTS_ADDED" or "EXPIRED_AUTHORIZATION_CODE"
                or "WRONG_AUTHORIZATION_CODE" or "ALREADY_AUTHORIZED" => new ConsentInvalidException(details),
            "ASPSP_RATE_LIMIT_EXCEEDED" => new AspspRateLimitedException(details, retryAfter),
            "ASPSP_ERROR" or "ASPSP_TIMEOUT" => new AspspUnavailableException(details),
            "UNAUTHORIZED_ACCESS" or "UNAUTHORIZED_IP" or "REDIRECT_URI_NOT_ALLOWED" or "INVALID_HOST" or "AUTHORIZATION_NOT_PROVIDED"
                => new ConnectorMisconfiguredException(details),
            "PSU_HEADER_NOT_PROVIDED" or "PSU_HEADER_INVALID" => new PsuHeadersRejectedException(details),
            "WRONG_TRANSACTIONS_PERIOD" or "WRONG_DATE_INTERVAL" or "DATE_FROM_IN_FUTURE" => new TransactionsPeriodRejectedException(details),
            null => FromStatus(details, status, retryAfter),
            _ when status == HttpStatusCode.TooManyRequests => new AspspRateLimitedException(details, retryAfter),
            _ when status == HttpStatusCode.RequestTimeout || status >= HttpStatusCode.InternalServerError => new AspspUnavailableException(details),
            _ => new ProviderErrorException(details),
        };
    }

    private static BankProviderException FromStatus(BankErrorDetails details, HttpStatusCode status, TimeSpan? retryAfter) => status switch
    {
        HttpStatusCode.TooManyRequests => new AspspRateLimitedException(details, retryAfter),
        HttpStatusCode.RequestTimeout => new AspspUnavailableException(details),
        >= HttpStatusCode.InternalServerError => new AspspUnavailableException(details),
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => new ConnectorMisconfiguredException(details),
        _ => new ProviderErrorException(details),
    };

    private static string? ReadErrorCode(ReadOnlySpan<byte> body)
    {
        try
        {
            var reader = new Utf8JsonReader(body);
            using var document = JsonDocument.ParseValue(ref reader);

            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.String
                    ? error.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

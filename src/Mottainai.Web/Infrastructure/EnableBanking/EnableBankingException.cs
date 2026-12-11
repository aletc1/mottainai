using System.Net;

namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>
/// Enable Banking answered with a non-success status. Only the status and the API error code are kept: the response
/// message can echo bank data, so it never reaches an exception message or a log.
/// </summary>
public sealed class EnableBankingException(HttpStatusCode statusCode, string? errorCode)
    : Exception($"Enable Banking returned {(int)statusCode} {errorCode ?? "(no error code)"}")
{
    public HttpStatusCode StatusCode { get; } = statusCode;

    /// <summary>The <c>error</c> field of the API error response, for example <c>EXPIRED_SESSION</c>.</summary>
    public string? ErrorCode { get; } = errorCode;
}

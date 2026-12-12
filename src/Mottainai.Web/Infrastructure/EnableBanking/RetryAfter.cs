namespace Mottainai.Web.Infrastructure.EnableBanking;

/// <summary>
/// The <c>Retry-After</c> header of a response (seconds or an HTTP date). The reference does not document it for Enable Banking, so it is read when present
/// and nothing depends on it being there. A bank's limit can mean hours: only a short wait is spent in-process.
/// </summary>
public static class RetryAfter
{
    /// <summary>The longest wait a request spends retrying a 429 inside the process; a longer one is reported to the caller instead.</summary>
    public static readonly TimeSpan MaxInProcess = TimeSpan.FromSeconds(30);

    public static TimeSpan? From(HttpResponseMessage response, DateTimeOffset now)
    {
        var header = response.Headers.RetryAfter;
        if (header is null)
        {
            return null;
        }

        var wait = header.Delta ?? (header.Date - now);

        return wait is { } value ? (value < TimeSpan.Zero ? TimeSpan.Zero : value) : null;
    }
}

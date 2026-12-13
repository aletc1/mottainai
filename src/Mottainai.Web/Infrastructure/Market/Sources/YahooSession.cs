using System.Net;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>
/// The cookie and "crumb" that Yahoo's quote endpoints ask for (what yfinance does). Singleton: the cookie jar must outlive the HTTP client handlers, which the
/// factory rebuilds, and one crumb serves every call until Yahoo rejects it.
/// </summary>
public sealed class YahooSession : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private string? _crumb;

    public CookieContainer Cookies { get; } = new();

    public void Invalidate() => _crumb = null;

    public void Dispose() => _gate.Dispose();

    public async Task<string> GetCrumbAsync(HttpClient http, string cookieUrl, CancellationToken cancellationToken)
    {
        if (_crumb is { } known)
        {
            return known;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_crumb is { } again)
            {
                return again;
            }

            // The answer of this first call is not used: its job is to leave the session cookie in the jar (it is often a 404, which the pipeline records as fine).
            using (var cookieRequest = new HttpRequestMessage(HttpMethod.Get, cookieUrl))
            {
                try
                {
                    using var _ = await http.SendAsync(cookieRequest, cancellationToken);
                }
                catch (HttpRequestException)
                {
                    throw new MarketSourceException(MarketSources.Yahoo, "network");
                }
            }

            var text = await MarketHttp.SendForTextAsync(http, MarketSources.Yahoo, new HttpRequestMessage(HttpMethod.Get, "v1/test/getcrumb"), cancellationToken);
            text = text.Trim();
            if (text.Length == 0 || text.Contains('<', StringComparison.Ordinal) || text.Contains(' ', StringComparison.Ordinal))
            {
                // HTML is the consent page; "Too Many Requests" is the throttle.
                throw new MarketSourceException(MarketSources.Yahoo, text.Contains('<', StringComparison.Ordinal) ? "consent-wall" : "rate-limited");
            }

            _crumb = text;

            return text;
        }
        finally
        {
            _gate.Release();
        }
    }
}

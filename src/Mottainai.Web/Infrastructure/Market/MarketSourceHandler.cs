using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market;

/// <summary>
/// The innermost handler of every market client (inside the retries, so each attempt waits for the rate limiter and is recorded). It never logs: a market URL
/// carries symbols and keys. Health gets the outcome as a technical code.
/// </summary>
public sealed class MarketSourceHandler(string source, MarketRateLimiters limiters, IMarketSourceHealth health) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using (await limiters.AcquireAsync(source, cancellationToken))
        {
            try
            {
                var response = await base.SendAsync(request, cancellationToken);
                var code = MarketHttp.CodeFor(response.StatusCode);
                // A 404 says "no such symbol", which is an answer and not a sign of the source being down.
                health.Record(source, code is null or "not-found", code is "not-found" ? null : code);

                return response;
            }
            catch (HttpRequestException)
            {
                health.Record(source, false, "network");
                throw;
            }
        }
    }
}

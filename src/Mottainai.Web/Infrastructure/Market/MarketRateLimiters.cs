using System.Collections.Concurrent;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace Mottainai.Web.Infrastructure.Market;

/// <summary>One token bucket per source, shared by every request and every replica of the HTTP client (the factory rebuilds handlers every couple of minutes). Calls wait their turn.</summary>
public sealed class MarketRateLimiters(IOptions<MarketOptions> options) : IDisposable
{
    private readonly ConcurrentDictionary<string, TokenBucketRateLimiter> _limiters = new();

    public ValueTask<RateLimitLease> AcquireAsync(string source, CancellationToken cancellationToken) =>
        _limiters.GetOrAdd(source, Create).AcquireAsync(1, cancellationToken);

    private TokenBucketRateLimiter Create(string source)
    {
        var perMinute = Math.Max(1, options.Value.Source(source).RequestsPerMinute ?? 30);

        return new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
        {
            TokenLimit = Math.Min(perMinute, 5), // a small burst: the pace is the point
            TokensPerPeriod = 1,
            ReplenishmentPeriod = TimeSpan.FromSeconds(60d / perMinute),
            QueueLimit = int.MaxValue,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true,
        });
    }

    public void Dispose()
    {
        foreach (var limiter in _limiters.Values)
        {
            limiter.Dispose();
        }
    }
}

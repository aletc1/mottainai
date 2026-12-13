using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.Web.Mcp;

/// <summary>
/// A lower budget for tools that change something, per connection and per person (a second connection does not double it). Taken only after the scope check, so a
/// call refused for lack of scope costs nothing. One refused by the person's window may already have spent a permit of its connection's: a small, bounded leak. Spent calls are refused as a tool error that says how long to wait, which a model can act on; a bare HTTP 429 mid-conversation it cannot.
/// </summary>
public sealed class McpWriteQuota(IOptions<McpOptions> options) : IDisposable
{
    private readonly PartitionedRateLimiter<string> _connection = Window(options.Value.WritesPerMinutePerConnection);

    private readonly PartitionedRateLimiter<string> _user = Window(options.Value.WritesPerMinutePerUser);

    /// <summary>Returns 0 when the write may go ahead, otherwise the seconds to wait.</summary>
    public int TryTake(string authorizationId, Guid userId)
    {
        foreach (var (limiter, key) in new[] { (_connection, "conn:" + authorizationId), (_user, "user:" + userId.ToString("N")) })
        {
            using var lease = limiter.AttemptAcquire(key);
            if (!lease.IsAcquired)
            {
                return lease.TryGetMetadata(MetadataName.RetryAfter, out var after) ? Math.Max(1, (int)Math.Ceiling(after.TotalSeconds)) : 60;
            }
        }

        return 0;
    }

    public void Dispose()
    {
        _connection.Dispose();
        _user.Dispose();
    }

    private static PartitionedRateLimiter<string> Window(int permits) =>
        PartitionedRateLimiter.Create<string, string>(key =>
            RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
}

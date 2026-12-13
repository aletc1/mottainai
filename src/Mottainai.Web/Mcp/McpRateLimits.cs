using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.Web.Mcp;

/// <summary>An admitted call: the concurrency slot it holds until the request ends, or the seconds to wait when it was refused.</summary>
public sealed class McpAdmission(RateLimitLease? slot, int retryAfterSeconds) : IDisposable
{
    public bool Admitted => slot is not null;

    public int RetryAfterSeconds { get; } = retryAfterSeconds;

    public void Dispose() => slot?.Dispose();
}

/// <summary>
/// Limits on <c>/mcp</c> per connection (an OpenIddict authorisation) and per person, in memory per replica like every other limit here. Concurrency is checked
/// first and held for the whole request, so a call that is refused or queued never spends a permit of the per-minute windows; it is what protects the database pool,
/// which a per-minute rate never did against parallel agents (a Trustalia postmortem). A person with several connections cannot multiply the budget: the user window
/// counts all of them.
/// </summary>
public sealed class McpRateLimits(IOptions<McpOptions> options) : IDisposable
{
    private readonly PartitionedRateLimiter<string> _concurrency = PartitionedRateLimiter.Create<string, string>(key =>
        RateLimitPartition.GetConcurrencyLimiter(key, _ => new ConcurrencyLimiterOptions
        {
            PermitLimit = options.Value.ConcurrentCallsPerConnection,
            QueueLimit = options.Value.QueuedCallsPerConnection,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
        }));

    private readonly PartitionedRateLimiter<string> _connectionWindow = Window(options.Value.CallsPerMinutePerConnection);

    private readonly PartitionedRateLimiter<string> _userWindow = Window(options.Value.CallsPerMinutePerUser);

    public async Task<McpAdmission> AdmitAsync(string authorizationId, Guid userId, CancellationToken cancellationToken)
    {
        var slot = await _concurrency.AcquireAsync("conn:" + authorizationId, 1, cancellationToken);
        if (!slot.IsAcquired)
        {
            slot.Dispose();
            return new McpAdmission(null, 5);
        }

        foreach (var (limiter, key) in new[] { (_connectionWindow, "conn:" + authorizationId), (_userWindow, "user:" + userId.ToString("N")) })
        {
            using var lease = limiter.AttemptAcquire(key);
            if (!lease.IsAcquired)
            {
                slot.Dispose();
                return new McpAdmission(null, lease.TryGetMetadata(MetadataName.RetryAfter, out var after) ? Math.Max(1, (int)Math.Ceiling(after.TotalSeconds)) : 60);
            }
        }

        return new McpAdmission(slot, 0);
    }

    public void Dispose()
    {
        _concurrency.Dispose();
        _connectionWindow.Dispose();
        _userWindow.Dispose();
    }

    private static PartitionedRateLimiter<string> Window(int permits) =>
        PartitionedRateLimiter.Create<string, string>(key =>
            RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
}

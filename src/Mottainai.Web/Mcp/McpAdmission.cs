using System.Threading.RateLimiting;

namespace Mottainai.Web.Mcp;

/// <summary>An admitted call: the concurrency slot it holds until the request ends, or the seconds to wait when it was refused.</summary>
public sealed class McpAdmission(RateLimitLease? slot, int retryAfterSeconds) : IDisposable
{
    public bool Admitted => slot is not null;

    public int RetryAfterSeconds { get; } = retryAfterSeconds;

    public void Dispose() => slot?.Dispose();
}

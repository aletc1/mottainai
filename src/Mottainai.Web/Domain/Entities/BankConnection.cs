using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Entities;

/// <summary>A bank session obtained through one connector. Banks list a 180-day maximum consent validity in the sandbox.</summary>
public sealed class BankConnection : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public Guid EbApplicationId { get; set; }

    public Guid OwnerUserId { get; set; }

    public required string AspspName { get; set; }

    public required string AspspCountry { get; set; }

    /// <summary><c>personal</c> or <c>business</c>.</summary>
    public string? PsuType { get; set; }

    public string? EbSessionId { get; set; }

    public DateTimeOffset? ValidUntil { get; set; }

    public ConnectionStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? LastSyncAt { get; set; }

    /// <summary>A technical code only: bank error text can carry financial data.</summary>
    public string? LastErrorCode { get; set; }

    /// <summary>Runs in a row that failed for a reason that may pass (the bank is unavailable or limits us); reset by a successful run or a reconnection.</summary>
    public int ConsecutiveFailures { get; set; }

    /// <summary>Earliest time the scheduler may try again after a transient failure (exponential backoff). Null when there is nothing to wait for.</summary>
    public DateTimeOffset? NextAttemptAt { get; set; }

    /// <summary>Days before the consent ends from which a connection is shown as expiring.</summary>
    public const int ExpiringDays = 14;

    /// <summary>Days before the consent ends from which a connection is shown as expiring soon.</summary>
    public const int ExpiringSoonDays = 3;

    /// <summary>Consecutive failed runs from which a connection is shown as needing attention.</summary>
    public const int FailuresForAttention = 3;

    /// <summary>
    /// The status a person sees, in priority order: Revoked, Expired, Error (stored, or too many failures in a row), RateLimited (waiting for the backoff), ExpiringSoon, Expiring, Active.
    /// Only some of these are stored; the end of the consent, the backoff and the failure count are computed here, so nothing has to run on the day a consent ends for the screen to be right.
    /// </summary>
    public ConnectionStatus StatusAt(DateTimeOffset now)
    {
        if (Status == ConnectionStatus.Revoked)
        {
            return ConnectionStatus.Revoked;
        }

        if (Status == ConnectionStatus.Expired || ValidUntil <= now)
        {
            return ConnectionStatus.Expired;
        }

        if (Status == ConnectionStatus.Error || ConsecutiveFailures >= FailuresForAttention)
        {
            return ConnectionStatus.Error;
        }

        if (NextAttemptAt > now)
        {
            return ConnectionStatus.RateLimited;
        }

        if (ValidUntil is { } until)
        {
            var left = until - now;
            if (left <= TimeSpan.FromDays(ExpiringSoonDays))
            {
                return ConnectionStatus.ExpiringSoon;
            }

            if (left <= TimeSpan.FromDays(ExpiringDays))
            {
                return ConnectionStatus.Expiring;
            }
        }

        return ConnectionStatus.Active;
    }

    /// <summary>
    /// Whether a session can be used to import: not revoked, not expired and not in a stored error. A connection that is only <em>shown</em> as Error or RateLimited because of failures is still
    /// usable (the backoff, not this, decides when the scheduler tries it), so it can recover by itself.
    /// </summary>
    public bool IsUsableAt(DateTimeOffset now) => Status == ConnectionStatus.Active && (ValidUntil is null || ValidUntil > now);
}

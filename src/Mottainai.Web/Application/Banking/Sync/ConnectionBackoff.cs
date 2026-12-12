using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Banking.Sync;

/// <summary>
/// What a run's outcome does to a connection's failure count and to when the scheduler may try it again. A failure that may pass (the bank is limiting or unavailable, or the run ran out of
/// time) waits an exponentially growing time, at least what the bank asked for; any other failure is retried at the next window; a session that is over is not retried at all (its status
/// says so). Three failures in a row make the connection show as needing attention (<see cref="BankConnection.FailuresForAttention"/>) but it keeps being tried, so it can recover by itself.
/// </summary>
public static class ConnectionBackoff
{
    public static bool IsTransient(string? code) => code is "rate-limited" or "bank-unavailable" or "time-budget";

    /// <summary><c>base × 2^(failures − 1)</c>, never more than <paramref name="cap"/>.</summary>
    public static TimeSpan Delay(int failures, TimeSpan baseDelay, TimeSpan cap)
    {
        var doublings = Math.Clamp(failures - 1, 0, 30);
        var delay = TimeSpan.FromTicks(Math.Min(baseDelay.Ticks * (1L << doublings), cap.Ticks));

        return delay < TimeSpan.Zero ? cap : delay;
    }

    /// <param name="connection">The connection the run was for.</param>
    /// <param name="status">How the run ended.</param>
    /// <param name="code">The run's technical error code, if any.</param>
    /// <param name="sessionEnded">The bank session is over (expired or revoked): the status changes and nothing is retried.</param>
    /// <param name="retryAfter">What the bank asked to wait, if it said.</param>
    /// <param name="now">The instant the run ended.</param>
    /// <param name="settings">The backoff base and cap.</param>
    public static void Record(BankConnection connection, SyncRunStatus status, string? code, bool sessionEnded, TimeSpan? retryAfter, DateTimeOffset now, ISyncSettings settings)
    {
        if (status == SyncRunStatus.Succeeded)
        {
            connection.ConsecutiveFailures = 0;
            connection.NextAttemptAt = null;

            return;
        }

        if (sessionEnded)
        {
            connection.NextAttemptAt = null;

            return;
        }

        if (status is not (SyncRunStatus.Failed or SyncRunStatus.Partial) || code == "connection-not-usable")
        {
            return;
        }

        if (status == SyncRunStatus.Partial && !IsTransient(code))
        {
            // Some accounts imported and one keeps failing for its own reasons (closed, not accessible): the connection works, and the run lists that account's code.
            // Counting it would turn a healthy connection into "Error" after three runs, for good.
            connection.ConsecutiveFailures = 0;
            connection.NextAttemptAt = null;

            return;
        }

        connection.ConsecutiveFailures++;
        if (!IsTransient(code))
        {
            connection.NextAttemptAt = null;

            return;
        }

        var wait = Delay(connection.ConsecutiveFailures, settings.BackoffBase, settings.BackoffCap);
        if (retryAfter is { } asked && asked > wait)
        {
            wait = asked < settings.BackoffCap ? asked : settings.BackoffCap;
        }

        connection.NextAttemptAt = now + wait;
    }
}

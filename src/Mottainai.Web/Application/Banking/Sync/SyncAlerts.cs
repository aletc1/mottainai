namespace Mottainai.Web.Application.Banking.Sync;

/// <summary>
/// The log events S11 will alert on, with stable ids and names, in one place. Ids, counts and technical codes only: the message of an exception or a bank can carry a stored value, so it is never
/// an argument here.
/// </summary>
public static partial class SyncAlerts
{
    public const int WindowFailedId = 7001;
    public const int NeedsAttentionId = 7002;
    public const int ExpiringId = 7003;
    public const int ExpiredId = 7004;

    /// <summary>A scheduled window in which every connection that ran failed.</summary>
    [LoggerMessage(EventId = WindowFailedId, EventName = "SyncWindowFailed", Level = LogLevel.Error, Message = "Sync window {WindowId} failed: {Failed} of {Connections} connections failed and none succeeded")]
    public static partial void WindowFailed(this ILogger logger, Guid windowId, int connections, int failed);

    /// <summary>A connection has failed its last <paramref name="consecutiveFailures"/> runs in a row.</summary>
    [LoggerMessage(EventId = NeedsAttentionId, EventName = "ConnectionNeedsAttention", Level = LogLevel.Warning, Message = "Connection {ConnectionId} needs attention: {ConsecutiveFailures} failures in a row ({Code})")]
    public static partial void NeedsAttention(this ILogger logger, Guid connectionId, int consecutiveFailures, string? code);

    /// <summary>A connection's consent ends in <paramref name="daysLeft"/> days (14 or fewer; 3 or fewer is urgent).</summary>
    [LoggerMessage(EventId = ExpiringId, EventName = "ConnectionExpiring", Level = LogLevel.Warning, Message = "Connection {ConnectionId} expires in {DaysLeft} days")]
    public static partial void Expiring(this ILogger logger, Guid connectionId, int daysLeft);

    /// <summary>A connection's session is over (expired by date or by the bank, or revoked) and somebody has to reconnect it.</summary>
    [LoggerMessage(EventId = ExpiredId, EventName = "ConnectionExpired", Level = LogLevel.Warning, Message = "Connection {ConnectionId} is {Status} and has to be reconnected")]
    public static partial void Expired(this ILogger logger, Guid connectionId, string status);
}

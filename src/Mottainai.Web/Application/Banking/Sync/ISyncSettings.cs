namespace Mottainai.Web.Application.Banking.Sync;

/// <summary>What the import needs from the <c>Sync</c> configuration (docs/sync.md). Values come from configuration, never from a request.</summary>
public interface ISyncSettings
{
    /// <summary>Days before the last booked movement from which an incremental fetch starts.</summary>
    int OverlapDays { get; }

    /// <summary>Days a pending movement may stay missing before it is cancelled.</summary>
    int PendingCancelAfterDays { get; }

    /// <summary>Accesses to a bank without a person present allowed per connection in any rolling 24 hours.</summary>
    int UnattendedDailyLimit { get; }

    /// <summary>The first wait after a transient failure; it doubles with each failure in a row, up to <see cref="BackoffCap"/>.</summary>
    TimeSpan BackoffBase { get; }

    TimeSpan BackoffCap { get; }
}

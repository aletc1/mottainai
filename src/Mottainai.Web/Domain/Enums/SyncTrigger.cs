namespace Mottainai.Web.Domain.Enums;

/// <summary>What started a synchronisation run.</summary>
public enum SyncTrigger
{
    Callback,
    Scheduled,
    Manual,

    /// <summary>A run the scheduler queues for a connection whose backoff has passed, outside a window.</summary>
    Retry,
}

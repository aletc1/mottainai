namespace Mottainai.Web.Domain.Enums;

/// <summary>What started a synchronisation run.</summary>
public enum SyncTrigger
{
    Callback,
    Scheduled,
    Manual,
}

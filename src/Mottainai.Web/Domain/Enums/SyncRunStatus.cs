namespace Mottainai.Web.Domain.Enums;

/// <summary>Outcome of a synchronisation run.</summary>
public enum SyncRunStatus
{
    Running,
    Succeeded,
    Failed,
    Partial,
}

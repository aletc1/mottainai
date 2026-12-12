namespace Mottainai.Web.Domain.Enums;

/// <summary>
/// Outcome of a synchronisation run. <c>Queued</c> is a run waiting for a worker (the queue of docs/decisions/0007-import-execution-model.md); stored as text, so new
/// values are appended.
/// </summary>
public enum SyncRunStatus
{
    Running,
    Succeeded,
    Failed,
    Partial,
    Queued,
}

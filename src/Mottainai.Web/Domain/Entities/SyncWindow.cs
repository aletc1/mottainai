namespace Mottainai.Web.Domain.Entities;

/// <summary>
/// One scheduled window (06:30 or 18:30 Madrid time, an instant) and what it did across every family. Global, not tenant-scoped, and counts only: it holds no tenant data, so the scheduler can
/// record and close it without a tenant scope. The unique <see cref="WindowAt"/> is how two replicas agree that only one plans a window (docs/decisions/0009-sync-concurrency-control.md).
/// </summary>
public sealed class SyncWindow
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public DateTimeOffset WindowAt { get; init; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Set when every connection has been looked at and its run queued or its skip counted. Without it the window is still being planned, or the process that planned it stopped half way.</summary>
    public DateTimeOffset? PlannedAt { get; set; }

    /// <summary>Set when every run of the window has ended.</summary>
    public DateTimeOffset? FinishedAt { get; set; }

    public int? DurationMs { get; set; }

    /// <summary>Connections that got a run in this window.</summary>
    public int Connections { get; set; }

    public int Succeeded { get; set; }

    public int Failed { get; set; }

    public int SkippedNotUsable { get; set; }

    public int SkippedBackoff { get; set; }

    public int SkippedBudget { get; set; }

    public int SkippedInProgress { get; set; }

    public int TxNew { get; set; }

    public int TxUpdated { get; set; }

    public int TxReconciled { get; set; }

    public int TxCancelled { get; set; }

    public int TxMissing { get; set; }

    /// <summary>Unattended accesses the window's runs used (their count of runs, one per connection).</summary>
    public int BudgetUsed { get; set; }
}

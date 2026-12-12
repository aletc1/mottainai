using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Entities;

/// <summary>
/// One import of a connection. It is also the work queue (docs/decisions/0007-import-execution-model.md): <c>Queued</c> waits for a worker, <c>Running</c> is held under
/// a lease that its worker renews, and a lease that has expired means the worker died, so another one resumes it. Nothing personal is stored here: the PSU context
/// of the person who started it lives in memory only.
/// </summary>
public sealed class SyncRun : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public Guid BankConnectionId { get; set; }

    public SyncTrigger Trigger { get; set; }

    public Guid? RequestedByUserId { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }

    public SyncRunStatus Status { get; set; }

    /// <summary>Until when the worker that took the run owns it; null while queued.</summary>
    public DateTimeOffset? LeaseUntil { get; set; }

    /// <summary>How many times a worker has taken the run: more than one means it was resumed.</summary>
    public int Attempt { get; set; }

    public int TxNew { get; set; }

    public int TxUpdated { get; set; }

    public int TxSkipped { get; set; }

    /// <summary>Pending movements this run matched to the booked ones that replaced them (docs/decisions/0008-pending-booked-reconciliation.md).</summary>
    public int TxReconciled { get; set; }

    /// <summary>Pending movements this run cancelled because they never booked.</summary>
    public int TxCancelled { get; set; }

    /// <summary>Movements the bank stopped returning that this run flagged for review (never deleted).</summary>
    public int TxMissing { get; set; }

    public string? ErrorCode { get; set; }

    /// <summary>The scheduled window this run belongs to (its instant), or null. With the connection it is unique, so two replicas firing one window queue one run (docs/decisions/0009-sync-concurrency-control.md).</summary>
    public DateTimeOffset? ScheduledFor { get; set; }

    public Guid? WindowId { get; set; }

    public int? DurationMs { get; set; }

    /// <summary>
    /// Whether the run called the bank without a person present, which is what the bank's daily limit counts. Set when the run is taken and no PSU context is held (or when the bank
    /// rejects the headers), before any call, so the count can never fall short.
    /// </summary>
    public bool Unattended { get; set; }

    /// <summary>Calls made to the bank, as evidence of how a run used the budget.</summary>
    public int BankCalls { get; set; }
}

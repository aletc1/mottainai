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

    public string? ErrorCode { get; set; }
}

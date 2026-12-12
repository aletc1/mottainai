using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Entities;

/// <summary>What one run did for one account: counts, the dates it reached and how deep the history went. A failure of one account does not stop the others.</summary>
public sealed class SyncRunAccount : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public Guid SyncRunId { get; init; }

    public Guid BankAccountId { get; init; }

    public SyncRunStatus Status { get; set; }

    public int TxNew { get; set; }

    public int TxUpdated { get; set; }

    public int TxSkipped { get; set; }

    public int TxReconciled { get; set; }

    public int TxCancelled { get; set; }

    public int TxMissing { get; set; }

    public DateOnly? OldestBookingDate { get; set; }

    public DateOnly? NewestBookingDate { get; set; }

    /// <summary><c>longest</c>, a window of the history ladder (<c>10y</c> ... <c>90d</c>) or <c>incremental</c>.</summary>
    public string? Strategy { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }

    public string? ErrorCode { get; set; }
}

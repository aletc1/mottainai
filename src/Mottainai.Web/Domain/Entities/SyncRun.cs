using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Entities;

public sealed class SyncRun : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public Guid BankConnectionId { get; set; }

    public SyncTrigger Trigger { get; set; }

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }

    public SyncRunStatus Status { get; set; }

    public int TxNew { get; set; }

    public int TxUpdated { get; set; }

    public string? ErrorCode { get; set; }
}

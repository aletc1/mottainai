namespace Mottainai.Web.Domain.Entities;

/// <summary>Table <c>audit_log</c>. Technical ids and codes only, never financial data. <c>UserId</c> has no foreign key so the trail survives a removed member; null means the system.</summary>
public sealed class AuditEntry : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public Guid? UserId { get; set; }

    public required string Action { get; set; }

    public string? TargetType { get; set; }

    public string? TargetId { get; set; }

    public DateTimeOffset At { get; set; }

    public string? Details { get; set; }
}

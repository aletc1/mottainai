using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Entities;

/// <summary>A bank session obtained through one connector. Banks list a 180-day maximum consent validity in the sandbox.</summary>
public sealed class BankConnection : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public Guid EbApplicationId { get; set; }

    public Guid OwnerUserId { get; set; }

    public required string AspspName { get; set; }

    public required string AspspCountry { get; set; }

    /// <summary><c>personal</c> or <c>business</c>.</summary>
    public string? PsuType { get; set; }

    public string? EbSessionId { get; set; }

    public DateTimeOffset? ValidUntil { get; set; }

    public ConnectionStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? LastSyncAt { get; set; }

    /// <summary>A technical code only: bank error text can carry financial data.</summary>
    public string? LastErrorCode { get; set; }
}

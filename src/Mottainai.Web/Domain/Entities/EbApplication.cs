using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Entities;

/// <summary>An Enable Banking application, shown as a "connector". The private key stays in Key Vault; only its name is stored.</summary>
public sealed class EbApplication : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public Guid OwnerUserId { get; set; }

    public required string EbAppId { get; set; }

    public required string DisplayName { get; set; }

    public string? KeyVaultKeyName { get; set; }

    public int AccountCapacity { get; set; }

    public EbApplicationStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

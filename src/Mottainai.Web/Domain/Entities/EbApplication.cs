using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Entities;

/// <summary>An Enable Banking application, shown as a "connector". The private key stays in Key Vault; only its name and the public certificate are stored.</summary>
public sealed class EbApplication : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public Guid OwnerUserId { get; set; }

    /// <summary>The application id Enable Banking assigned; null until the owner has pasted it and it has been validated.</summary>
    public string? EbAppId { get; set; }

    public required string DisplayName { get; set; }

    public string? KeyVaultKeyName { get; set; }

    /// <summary>The public certificate to upload to Enable Banking, kept so it can be downloaded again. It is not a secret.</summary>
    public string? PublicCertificatePem { get; set; }

    public int AccountCapacity { get; set; }

    public EbApplicationStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? ValidatedAt { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }
}

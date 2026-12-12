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

    /// <summary>Days before the consent ends from which a connection is shown as expiring.</summary>
    public const int ExpiringDays = 14;

    /// <summary>
    /// The status a person sees. <c>Expiring</c> and the end of the consent are computed, never stored: nothing has to run on the day a consent ends for the screen to be right.
    /// </summary>
    public ConnectionStatus StatusAt(DateTimeOffset now)
    {
        if (Status != ConnectionStatus.Active || ValidUntil is not { } until)
        {
            return Status;
        }

        return until <= now ? ConnectionStatus.Expired : until - now <= TimeSpan.FromDays(ExpiringDays) ? ConnectionStatus.Expiring : ConnectionStatus.Active;
    }

    /// <summary>Whether a session can be used to import: not revoked, not expired, not in error.</summary>
    public bool IsUsableAt(DateTimeOffset now) => StatusAt(now) is ConnectionStatus.Active or ConnectionStatus.Expiring;
}

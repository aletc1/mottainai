namespace Mottainai.Web.Domain.Entities;

/// <summary>
/// A bank authorisation in progress: the <c>state</c> sent to the bank, bound to a person, a tenant, a connector and a bank. Only the SHA-256 of the state is stored. It is
/// single use (<see cref="ConsumedAt"/>, with optimistic concurrency on <c>xmin</c>, so two simultaneous callbacks cannot both win) and short-lived.
/// </summary>
public sealed class BankAuthorisation : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public Guid UserId { get; init; }

    public Guid EbApplicationId { get; init; }

    /// <summary>Set when this authorisation reconnects an existing connection.</summary>
    public Guid? BankConnectionId { get; init; }

    public required string AspspName { get; init; }

    public required string AspspCountry { get; init; }

    public required string PsuType { get; init; }

    public DateTimeOffset ValidUntil { get; init; }

    public required byte[] StateHash { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset ExpiresAt { get; init; }

    public DateTimeOffset? ConsumedAt { get; set; }

    /// <summary>A technical code: <c>connected</c>, <c>bank_error</c>, <c>wrong_user</c>... never bank text.</summary>
    public string? OutcomeCode { get; set; }

    public bool CanBeUsedAt(DateTimeOffset now) => ConsumedAt is null && now < ExpiresAt;
}

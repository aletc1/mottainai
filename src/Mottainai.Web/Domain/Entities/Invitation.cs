using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Domain.Entities;

/// <summary>
/// An invitation to join a family. Only the SHA-256 of the token is stored, so a database leak cannot be turned into a valid link. It is single use
/// (optimistic concurrency on <c>xmin</c> makes two simultaneous acceptances fail), expiring and revocable. User ids have no foreign key, like in
/// <c>audit_log</c>, so the trail survives a removed member; <see cref="CreatedByUserId"/> is null when the system created it.
/// </summary>
public sealed class Invitation : ITenantScoped
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TenantId { get; set; }

    public required byte[] TokenHash { get; init; }

    public MemberRole Role { get; init; }

    /// <summary>A hint shown to the invitee, never used to match an account.</summary>
    public string? EmailHint { get; init; }

    public Guid? CreatedByUserId { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset ExpiresAt { get; init; }

    public DateTimeOffset? AcceptedAt { get; set; }

    public Guid? AcceptedByUserId { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public bool CanBeAcceptedAt(DateTimeOffset now) => AcceptedAt is null && RevokedAt is null && now < ExpiresAt;

    public InvitationState StateAt(DateTimeOffset now) =>
        AcceptedAt is not null ? InvitationState.Accepted
        : RevokedAt is not null ? InvitationState.Revoked
        : now >= ExpiresAt ? InvitationState.Expired
        : InvitationState.Pending;
}

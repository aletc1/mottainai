using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Accounts;

/// <summary>What the sign-in needs to know about an invitation before it knows the tenant. Plain values only, never a tracked entity.</summary>
public sealed record InvitationInfo(Guid Id, Guid TenantId, string TenantName, MemberRole Role, string? EmailHint, DateTimeOffset ExpiresAt, InvitationState State);

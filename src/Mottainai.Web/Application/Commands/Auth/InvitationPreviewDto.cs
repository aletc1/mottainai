namespace Mottainai.Web.Application.Commands.Auth;

/// <summary>What the invitee may see before signing in. Deliberately little: the family name and the role.</summary>
public sealed record InvitationPreviewDto(string FamilyName, string Role, DateTimeOffset ExpiresAt);

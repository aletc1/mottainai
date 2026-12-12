namespace Mottainai.Web.Application.Commands.Invitations;

/// <summary><see cref="Token"/> is the secret of the link. It exists only in this response: the database keeps its hash.</summary>
public sealed record CreatedInvitationDto(Guid Id, string Token, string Role, DateTimeOffset ExpiresAt);

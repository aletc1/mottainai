namespace Mottainai.Web.Application.Commands.Invitations;

public sealed record InvitationDto(Guid Id, string Role, string? EmailHint, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, string State);

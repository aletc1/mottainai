using Mottainai.Web.Application.Commands.Invitations;

namespace Mottainai.Web.Application.Commands.Admin;

public sealed record CreatedFamilyDto(Guid TenantId, string Name, CreatedInvitationDto? OwnerInvitation);

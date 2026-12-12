namespace Mottainai.Web.Controllers.Responses;

public sealed record CreatedFamilyResponse(Guid TenantId, string Name, CreatedInvitationResponse? OwnerInvitation);

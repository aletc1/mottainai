using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Controllers.Requests;

public sealed record CreateInvitationRequest(MemberRole Role, string? EmailHint);

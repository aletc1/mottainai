using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Controllers.Requests;

public sealed record ChangeRoleRequest(MemberRole Role);

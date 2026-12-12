using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Accounts;

public sealed record MembershipInfo(Guid TenantId, MemberRole Role);

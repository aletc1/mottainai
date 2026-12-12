using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Members;

public sealed record ChangeMemberRole(Guid UserId, MemberRole Role) : IRequest<ChangeMemberRole, ValueTask<Result>>;

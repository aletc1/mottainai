using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Admin;

public sealed record RevokeOwnerInvitation(Guid TenantId, Guid InvitationId) : IRequest<RevokeOwnerInvitation, ValueTask<Result>>;

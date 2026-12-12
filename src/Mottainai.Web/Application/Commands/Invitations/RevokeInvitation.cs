using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Invitations;

public sealed record RevokeInvitation(Guid InvitationId) : IRequest<RevokeInvitation, ValueTask<Result>>;

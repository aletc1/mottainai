using DispatchR.Abstractions.Send;

namespace Mottainai.Web.Application.Commands.Invitations;

public sealed record ListInvitations : IRequest<ListInvitations, ValueTask<IReadOnlyList<InvitationDto>>>;

using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Invitations;

public sealed record CreateInvitation(MemberRole Role, string? EmailHint) : IRequest<CreateInvitation, ValueTask<Result<CreatedInvitationDto>>>;

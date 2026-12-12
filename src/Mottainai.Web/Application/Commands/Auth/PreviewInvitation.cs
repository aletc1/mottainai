using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Common;

namespace Mottainai.Web.Application.Commands.Auth;

/// <summary>Checks an invitation token (from the link) without consuming it. Every failure answers the same, so a token cannot be probed.</summary>
public sealed record PreviewInvitation(string Token) : IRequest<PreviewInvitation, ValueTask<Result<InvitationPreviewDto>>>;

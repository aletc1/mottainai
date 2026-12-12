using Mottainai.Web.Application.Commands.Invitations;
using Mottainai.Web.Controllers.Responses;

namespace Mottainai.Web.Infrastructure.Authentication;

public static class InvitationLinks
{
    /// <summary>The link the Owner copies. The token sits in the fragment: it never reaches a server, a trace or a Referer.</summary>
    public static CreatedInvitationResponse ToResponse(CreatedInvitationDto invitation, HttpRequest request, AuthOptions options)
    {
        var origin = string.IsNullOrWhiteSpace(options.PublicOrigin) ? $"{request.Scheme}://{request.Host}" : options.PublicOrigin.TrimEnd('/');
        return new CreatedInvitationResponse(invitation.Id, invitation.Role, invitation.ExpiresAt, $"{origin}/invite#{invitation.Token}");
    }
}

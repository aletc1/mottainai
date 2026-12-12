using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.Invitations;

namespace Mottainai.Web.Application.Commands.Auth;

public sealed class PreviewInvitationHandler(IPreTenantLookups lookups, TimeProvider clock)
    : IRequestHandler<PreviewInvitation, ValueTask<Result<InvitationPreviewDto>>>
{
    public async ValueTask<Result<InvitationPreviewDto>> Handle(PreviewInvitation request, CancellationToken cancellationToken)
    {
        var invalid = Result.Fail<InvitationPreviewDto>(ErrorKind.NotFound, "invitation-invalid");
        if (!InvitationToken.LooksValid(request.Token))
        {
            return invalid;
        }

        var info = await lookups.FindInvitationAsync(InvitationToken.Hash(request.Token), cancellationToken);
        if (info is null || info.State != InvitationState.Pending || clock.GetUtcNow() >= info.ExpiresAt)
        {
            return invalid;
        }

        return Result.Ok(new InvitationPreviewDto(info.TenantName, info.Role.ToString(), info.ExpiresAt));
    }
}

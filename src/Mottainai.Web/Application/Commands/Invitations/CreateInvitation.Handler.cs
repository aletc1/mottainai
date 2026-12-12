using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Invitations;

namespace Mottainai.Web.Application.Commands.Invitations;

public sealed class CreateInvitationHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock)
    : IRequestHandler<CreateInvitation, ValueTask<Result<CreatedInvitationDto>>>
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(72);

    public async ValueTask<Result<CreatedInvitationDto>> Handle(CreateInvitation request, CancellationToken cancellationToken)
    {
        var hint = string.IsNullOrWhiteSpace(request.EmailHint) ? null : request.EmailHint.Trim();
        if (!Enum.IsDefined(request.Role) || hint is { Length: > 320 })
        {
            return Result.Fail<CreatedInvitationDto>(ErrorKind.Invalid, "invalid-invitation");
        }

        var now = clock.GetUtcNow();
        var (token, hash) = InvitationToken.Generate();
        var invitation = new Invitation
        {
            TokenHash = hash,
            Role = request.Role,
            EmailHint = hint,
            CreatedByUserId = current.UserId,
            CreatedAt = now,
            ExpiresAt = now + Lifetime,
        };

        db.Invitations.Add(invitation);
        db.AuditLog.Add(AuditEntries.Create(current.UserId, "invitation.created", now, nameof(Invitation), invitation.Id.ToString(), new { role = invitation.Role.ToString() }));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok(new CreatedInvitationDto(invitation.Id, token, invitation.Role.ToString(), invitation.ExpiresAt));
    }
}

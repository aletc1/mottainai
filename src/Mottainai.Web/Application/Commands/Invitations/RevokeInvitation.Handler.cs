using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.Invitations;

public sealed class RevokeInvitationHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock)
    : IRequestHandler<RevokeInvitation, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(RevokeInvitation request, CancellationToken cancellationToken)
    {
        // The query filter limits this to the caller's family: another family's invitation is simply not found.
        var invitation = await db.Invitations.SingleOrDefaultAsync(i => i.Id == request.InvitationId, cancellationToken);
        if (invitation is null)
        {
            return Result.Fail(ErrorKind.NotFound, "invitation-not-found");
        }

        var now = clock.GetUtcNow();
        if (invitation.AcceptedAt is not null)
        {
            return Result.Fail(ErrorKind.Conflict, "invitation-already-accepted");
        }

        if (invitation.RevokedAt is null)
        {
            invitation.RevokedAt = now;
            db.AuditLog.Add(AuditEntries.Create(current.UserId, "invitation.revoked", now, nameof(Invitation), invitation.Id.ToString()));
            await db.SaveChangesAsync(cancellationToken);
        }

        return Result.Ok();
    }
}

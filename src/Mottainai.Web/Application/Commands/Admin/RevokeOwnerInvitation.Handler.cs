using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application.Commands.Admin;

/// <summary>Revokes a pending invitation of a family. The scope is that family's, so only its invitation table is reachable; no family data is read.</summary>
public sealed class RevokeOwnerInvitationHandler(IAppDbContext db, ITenantScopeFactory scopes, ICurrentUser current, TimeProvider clock)
    : IRequestHandler<RevokeOwnerInvitation, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(RevokeOwnerInvitation request, CancellationToken cancellationToken)
    {
        using var scope = scopes.BeginTenantScope(request.TenantId);

        var invitation = await db.Invitations.SingleOrDefaultAsync(i => i.Id == request.InvitationId, cancellationToken);
        if (invitation is null)
        {
            return Result.Fail(ErrorKind.NotFound, "invitation-not-found");
        }

        if (invitation.AcceptedAt is not null)
        {
            return Result.Fail(ErrorKind.Conflict, "invitation-already-accepted");
        }

        if (invitation.RevokedAt is null)
        {
            var now = clock.GetUtcNow();
            invitation.RevokedAt = now;
            db.AuditLog.Add(AuditEntries.Create(current.UserId, "invitation.revoked", now, nameof(Invitation), invitation.Id.ToString()));
            await db.SaveChangesAsync(cancellationToken);
        }

        return Result.Ok();
    }
}

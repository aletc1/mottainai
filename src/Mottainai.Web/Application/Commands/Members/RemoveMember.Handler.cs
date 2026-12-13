using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Application.OAuth;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Members;

/// <summary>
/// Removes a member. Their sessions, MCP connections and external logins are revoked first and always, so they are out at once. The membership and the user are then
/// deleted unless something still refers to them (a share of a joint account, a connector or a connection they own): that is a 409 until those are
/// reassigned, and the access stays revoked meanwhile. A platform administrator is a global account that a family Owner must not be able to destroy: for them only
/// the membership (and their sessions) go; the user, the logins and the administrator grant stay. If the membership cannot be deleted either, nothing changes (409).
/// </summary>
public sealed class RemoveMemberHandler(IAppDbContext db, IUserAccountStore users, ISessionRevoker sessions, IConnectedApps connectedApps, ICurrentUser current, TimeProvider clock)
    : IRequestHandler<RemoveMember, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(RemoveMember request, CancellationToken cancellationToken)
    {
        var member = await db.TenantMembers.SingleOrDefaultAsync(m => m.UserId == request.UserId, cancellationToken);
        if (member is null)
        {
            return Result.Fail(ErrorKind.NotFound, "member-not-found");
        }

        if (member.UserId == current.UserId)
        {
            return Result.Fail(ErrorKind.Conflict, "cannot-remove-self");
        }

        if (member.Role == MemberRole.Owner && await db.TenantMembers.CountAsync(m => m.Role == MemberRole.Owner, cancellationToken) <= 1)
        {
            return Result.Fail(ErrorKind.Conflict, "last-owner");
        }

        var now = clock.GetUtcNow();
        var isPlatformAdmin = await users.IsPlatformAdminAsync(member.UserId, cancellationToken);
        var inUse = await db.BankAccountHolders.AnyAsync(h => h.UserId == member.UserId, cancellationToken)
            || await db.EbApplications.AnyAsync(a => a.OwnerUserId == member.UserId, cancellationToken)
            || await db.BankConnections.AnyAsync(c => c.OwnerUserId == member.UserId, cancellationToken);

        // An administrator keeps their login, so the only way to take the family away from them is to delete the membership. If that is blocked, nothing is
        // changed at all: revoking their sessions would only make them sign in again, and saying "revoked" would be untrue.
        if (isPlatformAdmin && inUse)
        {
            return Result.Fail(ErrorKind.Conflict, "member-in-use");
        }

        await sessions.RevokeAllAsync(member.UserId, cancellationToken);

        // Their MCP connections go with their sessions: Claude must lose access to this family at once (the guard and the refresh also re-check membership).
        await connectedApps.RevokeAllAsync(member.UserId, cancellationToken);
        if (!isPlatformAdmin)
        {
            await users.RemoveAllLoginsAsync(member.UserId, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);

        if (inUse)
        {
            db.AuditLog.Add(AuditEntries.Create(current.UserId, "member.access_revoked", now, nameof(TenantMember), member.UserId.ToString()));
            await db.SaveChangesAsync(cancellationToken);
            return Result.Fail(ErrorKind.Conflict, "member-in-use");
        }

        // A started or abandoned bank connection leaves a row that references the membership; it has no value without the person.
        db.BankAuthorisations.RemoveRange(await db.BankAuthorisations.Where(a => a.UserId == member.UserId).ToListAsync(cancellationToken));
        db.TenantMembers.Remove(member);
        if (!isPlatformAdmin)
        {
            await users.DeleteUserAsync(member.UserId, cancellationToken);
        }

        db.AuditLog.Add(AuditEntries.Create(current.UserId, "member.removed", now, nameof(TenantMember), member.UserId.ToString()));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok();
    }
}

using DispatchR.Abstractions.Send;
using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.Web.Application.Commands.Members;

public sealed class ChangeMemberRoleHandler(IAppDbContext db, ICurrentUser current, TimeProvider clock)
    : IRequestHandler<ChangeMemberRole, ValueTask<Result>>
{
    public async ValueTask<Result> Handle(ChangeMemberRole request, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(request.Role))
        {
            return Result.Fail(ErrorKind.Invalid, "invalid-role");
        }

        var member = await db.TenantMembers.SingleOrDefaultAsync(m => m.UserId == request.UserId, cancellationToken);
        if (member is null)
        {
            return Result.Fail(ErrorKind.NotFound, "member-not-found");
        }

        if (member.Role == request.Role)
        {
            return Result.Ok();
        }

        if (member.Role == MemberRole.Owner && await db.TenantMembers.CountAsync(m => m.Role == MemberRole.Owner, cancellationToken) <= 1)
        {
            return Result.Fail(ErrorKind.Conflict, "last-owner");
        }

        member.Role = request.Role;
        db.AuditLog.Add(AuditEntries.Create(current.UserId, "member.role_changed", clock.GetUtcNow(), nameof(TenantMember), member.UserId.ToString(), new { role = request.Role.ToString() }));
        await db.SaveChangesAsync(cancellationToken);

        return Result.Ok();
    }
}

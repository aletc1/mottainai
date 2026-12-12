using DispatchR;
using DispatchR.Abstractions.Send;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Commands.Invitations;
using Mottainai.Web.Application.Commands.Tenants;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.Invitations;

namespace Mottainai.Web.Application.Commands.Admin;

/// <summary>
/// The platform administrator creates a family and either becomes its Owner or gets an Owner invitation for someone else. The tenant scope opened here
/// is the one of the family just created; the administrator never reads another family's data.
/// </summary>
public sealed class CreateFamilyHandler(IMediator mediator, IAppDbContext db, IPreTenantLookups lookups, ITenantScopeFactory scopes, ICurrentUser current, TimeProvider clock)
    : IRequestHandler<CreateFamily, ValueTask<Result<CreatedFamilyDto>>>
{
    public async ValueTask<Result<CreatedFamilyDto>> Handle(CreateFamily request, CancellationToken cancellationToken)
    {
        var name = request.Name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 200 || !Enum.IsDefined(request.Owner))
        {
            return Result.Fail<CreatedFamilyDto>(ErrorKind.Invalid, "invalid-family");
        }

        if (current.UserId is not { } adminId)
        {
            return Result.Fail<CreatedFamilyDto>(ErrorKind.Forbidden, "no-session");
        }

        // One person belongs to one family.
        if (request.Owner == FamilyOwner.Me && await lookups.FindMembershipAsync(adminId, cancellationToken) is not null)
        {
            return Result.Fail<CreatedFamilyDto>(ErrorKind.Conflict, "admin-already-in-a-family");
        }

        var tenantId = await mediator.Send(new CreateTenant(name), cancellationToken);

        using var scope = scopes.BeginTenantScope(tenantId);
        var now = clock.GetUtcNow();
        db.AuditLog.Add(AuditEntries.Create(adminId, "tenant.created", now, nameof(Tenant), tenantId.ToString()));

        CreatedInvitationDto? invitationDto = null;
        if (request.Owner == FamilyOwner.Me)
        {
            db.TenantMembers.Add(new TenantMember { UserId = adminId, Role = MemberRole.Owner });
        }
        else
        {
            var (token, hash) = InvitationToken.Generate();
            var invitation = new Invitation { TokenHash = hash, Role = MemberRole.Owner, CreatedByUserId = adminId, CreatedAt = now, ExpiresAt = now + CreateInvitationHandler.Lifetime };
            db.Invitations.Add(invitation);
            db.AuditLog.Add(AuditEntries.Create(adminId, "invitation.created", now, nameof(Invitation), invitation.Id.ToString(), new { role = nameof(MemberRole.Owner) }));
            invitationDto = new CreatedInvitationDto(invitation.Id, token, nameof(MemberRole.Owner), invitation.ExpiresAt);
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result.Ok(new CreatedFamilyDto(tenantId, name, invitationDto));
    }
}

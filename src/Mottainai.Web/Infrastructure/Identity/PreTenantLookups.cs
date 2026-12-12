using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Identity;

/// <summary>
/// The lookups that happen before the tenant is known. Each opens a DI scope of its own (so its DbContext is its own) and the system scope inside
/// it, and returns plain values: the caller's context never holds another tenant's rows (docs/decisions/0002).
/// </summary>
public sealed class PreTenantLookups(IServiceScopeFactory scopes, ITenantScopeFactory tenancy, TimeProvider clock) : IPreTenantLookups
{
    public async Task<MembershipInfo?> FindMembershipAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        using var system = tenancy.BeginSystemScope("sign-in membership lookup");
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();

        return await db.TenantMembers.Where(m => m.UserId == userId).Select(m => new MembershipInfo(m.TenantId, m.Role)).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<InvitationInfo?> FindInvitationAsync(byte[] tokenHash, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        using var system = tenancy.BeginSystemScope("invitation lookup by token hash");
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();

        var row = await db.Invitations
            .Where(i => i.TokenHash == tokenHash)
            .Join(db.Tenants, i => i.TenantId, t => t.Id, (i, t) => new { Invitation = i, TenantName = t.Name })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null
            ? null
            : new InvitationInfo(row.Invitation.Id, row.Invitation.TenantId, row.TenantName, row.Invitation.Role, row.Invitation.EmailHint, row.Invitation.ExpiresAt, row.Invitation.StateAt(clock.GetUtcNow()));
    }
}

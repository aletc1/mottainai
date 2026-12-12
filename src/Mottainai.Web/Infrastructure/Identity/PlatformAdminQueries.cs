using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Identity;

/// <summary>Counts per family for the platform administrator, from a DbContext of its own in the system scope. Metadata only: no transaction, account or amount is touched.</summary>
public sealed class PlatformAdminQueries(IServiceScopeFactory scopes, ITenantScopeFactory tenancy, TimeProvider clock) : IPlatformAdminQueries
{
    public async Task<IReadOnlyList<TenantSummary>> ListTenantsAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        using var system = tenancy.BeginSystemScope("platform admin tenant listing");
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        var now = clock.GetUtcNow();

        return await db.Tenants
            .OrderBy(t => t.CreatedAt)
            .Select(t => new TenantSummary(
                t.Id,
                t.Name,
                t.CreatedAt,
                db.TenantMembers.Count(m => m.TenantId == t.Id),
                db.Invitations.Count(i => i.TenantId == t.Id && i.AcceptedAt == null && i.RevokedAt == null && i.ExpiresAt > now)))
            .ToListAsync(cancellationToken);
    }
}

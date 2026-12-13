using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Application.OAuth;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// Membership of the bound tenant, read inside a tenant scope of its own on its own DbContext: this is the tenant's own data, so no system scope is involved,
/// and the caller's context never sees it.
/// </summary>
public sealed class McpMembership(IServiceScopeFactory scopes, ITenantScopeFactory tenancy) : IMcpMembership
{
    public async Task<bool> IsMemberAsync(Guid userId, Guid tenantId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        using var tenant = tenancy.BeginTenantScope(tenantId);
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        return await db.TenantMembers.AnyAsync(m => m.UserId == userId, cancellationToken);
    }
}

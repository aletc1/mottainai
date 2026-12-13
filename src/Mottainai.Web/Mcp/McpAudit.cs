using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Mcp;

/// <summary>
/// One audit row per tool call: who (user and connection's client), which tool and the outcome. Never the arguments and never the result (they carry bank text and
/// amounts). Written on a DbContext of its own, so a handler that failed halfway cannot have its pending changes saved by the audit, and an audit failure cannot
/// undo a call that succeeded.
/// </summary>
public sealed class McpAudit(IServiceScopeFactory scopes, ITenantScopeFactory tenancy, TimeProvider clock)
{
    public async Task RecordAsync(McpCaller caller, string tool, string outcome, CancellationToken cancellationToken)
    {
        if (caller.TenantId == Guid.Empty)
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        using var tenant = tenancy.BeginTenantScope(caller.TenantId);
        var db = scope.ServiceProvider.GetRequiredService<MottainaiDbContext>();
        db.AuditLog.Add(AuditEntries.Create(caller.UserId, "mcp.tool.called", clock.GetUtcNow(), "mcp_tool", tool, new { origin = "Mcp", client = ClientLabel(caller.ClientId), tool, outcome }));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string ClientLabel(string clientId) => Uri.TryCreate(clientId, UriKind.Absolute, out var uri) ? uri.Host : clientId;
}

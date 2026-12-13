using System.Security.Claims;
using Mottainai.Web.Infrastructure.Authentication;
using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.Web.Mcp;

/// <summary>The connection making the current MCP call, read from the principal the guard built from the access token (nothing else: no header, no argument).</summary>
public sealed class McpCaller(IHttpContextAccessor accessor)
{
    private ClaimsPrincipal User => accessor.HttpContext?.User ?? new ClaimsPrincipal();

    public bool IsConnected => McpClaims.IsMcpPrincipal(User);

    public Guid UserId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;

    public Guid TenantId => Guid.TryParse(User.FindFirstValue(AuthClaims.TenantId), out var id) ? id : Guid.Empty;

    public string ClientId => User.FindFirstValue(McpClaims.ClientId) ?? "unknown";

    public string AuthorizationId => User.FindFirstValue(McpClaims.AuthorizationId) ?? string.Empty;

    public IReadOnlyList<string> Scopes => McpClaims.ScopesOf(User);

    public bool Allows(McpAccess access) => access switch
    {
        McpAccess.Read => Scopes.Contains(McpScopes.Read) || Scopes.Contains(McpScopes.Write),
        McpAccess.Write => Scopes.Contains(McpScopes.Write),
        _ => false,
    };
}

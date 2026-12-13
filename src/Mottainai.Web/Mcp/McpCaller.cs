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

    /// <summary>The client named the way the audit names it: the host of a metadata-document id, or the registered id.</summary>
    public string ClientLabel => Uri.TryCreate(ClientId, UriKind.Absolute, out var uri) ? uri.Host : ClientId;

    public string AuthorizationId => User.FindFirstValue(McpClaims.AuthorizationId) ?? string.Empty;

    public IReadOnlyList<string> Scopes => McpClaims.ScopesOf(User);

    public bool Allows(McpAccess access) => access switch
    {
        McpAccess.Read => Scopes.Contains(McpScopes.Read) || Scopes.Contains(McpScopes.Write),
        McpAccess.Write => Scopes.Contains(McpScopes.Write),
        McpAccess.MarketRead => Scopes.Contains(McpScopes.MarketRead),
        // Saving an analysis presupposes reading the market; the server grants it only together, and this keeps it so for any token.
        McpAccess.InvestmentWrite => Scopes.Contains(McpScopes.InvestmentWrite) && Scopes.Contains(McpScopes.MarketRead),
        _ => false,
    };
}

using System.Security.Claims;
using OpenIddict.Abstractions;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>The claims of the principal the MCP guard builds from a validated access token, and the readers that tolerate OpenIddict's public and private spellings.</summary>
public static class McpClaims
{
    public const string ClientId = "mottainai:mcp_client";

    public const string AuthorizationId = "mottainai:mcp_authorization";

    public const string Scope = "mottainai:mcp_scope";

    public const string AuthenticationType = "McpBearer";

    public static bool IsMcpPrincipal(ClaimsPrincipal principal) => principal.HasClaim(c => c.Type == AuthorizationId);

    public static IReadOnlyList<string> Scopes(ClaimsPrincipal token) =>
        token.FindAll(OpenIddictConstants.Claims.Scope).Concat(token.FindAll(OpenIddictConstants.Claims.Private.Scope))
            .SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Distinct(StringComparer.Ordinal).ToList();

    public static IReadOnlyList<string> Audiences(ClaimsPrincipal token) =>
        token.FindAll(OpenIddictConstants.Claims.Audience).Concat(token.FindAll(OpenIddictConstants.Claims.Private.Audience)).Select(c => c.Value).Distinct(StringComparer.Ordinal).ToList();

    public static string? ClientIdOf(ClaimsPrincipal token) =>
        token.FindFirst(OpenIddictConstants.Claims.ClientId)?.Value ?? token.FindFirst(OpenIddictConstants.Claims.AuthorizedParty)?.Value ?? token.FindFirst(OpenIddictConstants.Claims.Private.Presenter)?.Value;

    /// <summary>The scopes of the current MCP principal (set by the guard).</summary>
    public static IReadOnlyList<string> ScopesOf(ClaimsPrincipal mcpPrincipal) => mcpPrincipal.FindAll(Scope).Select(c => c.Value).ToList();
}

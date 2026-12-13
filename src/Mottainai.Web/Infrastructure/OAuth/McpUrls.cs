using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// Every public URL of the MCP server, derived once from <c>Auth:PublicOrigin</c> and never from the request host (behind Front Door the app sees its own
/// host). The issuer keeps its trailing slash and the protected-resource metadata must repeat it byte for byte; the resource does not have one.
/// </summary>
public sealed class McpUrls
{
    public McpUrls(IOptions<AuthOptions> auth)
    {
        Origin = (string.IsNullOrWhiteSpace(auth.Value.PublicOrigin) ? "https://localhost:7443" : auth.Value.PublicOrigin).TrimEnd('/');
    }

    public string Origin { get; }

    /// <summary>The OpenIddict issuer, with a trailing slash.</summary>
    public string Issuer => Origin + "/";

    /// <summary>The audience (RFC 8707) every MCP access token carries, and the only one <c>/mcp</c> accepts.</summary>
    public string Resource => Origin + "/mcp";

    public string ProtectedResourceMetadata => Origin + "/.well-known/oauth-protected-resource/mcp";

    public string RegistrationEndpoint => Origin + "/oauth/register";

    public string AuthorizationEndpoint => Origin + "/oauth/authorize";

    public string TokenEndpoint => Origin + "/oauth/token";

    public string RevocationEndpoint => Origin + "/oauth/revoke";

    public string JsonWebKeySetUri => Origin + "/.well-known/jwks";

    public static bool SameResource(string? candidate, string resource) =>
        candidate is not null && string.Equals(candidate.TrimEnd('/'), resource.TrimEnd('/'), StringComparison.Ordinal);
}

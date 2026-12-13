using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.Web.Hosting;

/// <summary>
/// <c>Mcp:Enabled=false</c> also hides the authorisation server's discovery documents. OpenIddict answers them inside the authentication middleware, so this runs before it:
/// otherwise they would keep advertising a registration endpoint and metadata-document support for a server that is switched off.
/// </summary>
public sealed class DiscoveryKillSwitchMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IOptions<McpOptions> options)
    {
        if (!options.Value.Enabled && IsDiscoveryDocument(context.Request.Path))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await next(context);
    }

    private static bool IsDiscoveryDocument(PathString path) =>
        path.StartsWithSegments("/.well-known/oauth-authorization-server") || path.StartsWithSegments("/.well-known/openid-configuration");
}

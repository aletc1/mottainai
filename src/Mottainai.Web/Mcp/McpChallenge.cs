using Mottainai.Web.Infrastructure.OAuth;

namespace Mottainai.Web.Mcp;

/// <summary>
/// The 401 and 403 challenges of <c>/mcp</c>. Claude only starts (or restarts) sign-in on a transport-level 401, and learns where to go from
/// <c>resource_metadata</c>; a 403 <c>insufficient_scope</c> makes it ask again with the scopes listed. The texts are fixed: nothing from the request is echoed.
/// </summary>
public static class McpChallenge
{
    private static readonly string AdvertisedScopes = string.Join(' ', McpScopes.Advertised);

    public static Task WriteAsync(HttpContext context, McpUrls urls, int status, string? error = null, string? description = null)
    {
        var header = error is null
            ? $"Bearer resource_metadata=\"{urls.ProtectedResourceMetadata}\", scope=\"{AdvertisedScopes}\""
            : $"Bearer error=\"{error}\", error_description=\"{description}\", resource_metadata=\"{urls.ProtectedResourceMetadata}\", scope=\"{AdvertisedScopes}\"";

        context.Response.StatusCode = status;
        context.Response.Headers.WWWAuthenticate = header;
        context.Response.Headers.CacheControl = "no-store";
        return error is null ? Task.CompletedTask : context.Response.WriteAsJsonAsync(new { error, error_description = description });
    }
}

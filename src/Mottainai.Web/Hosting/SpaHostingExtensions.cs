namespace Mottainai.Web.Hosting;

/// <summary>Serves the built SPA from <c>wwwroot</c> (same origin as the API, so no CORS).</summary>
public static class SpaHostingExtensions
{
    // The entry document, the service worker and its manifest must always be revalidated so a new deploy is picked up.
    private static readonly HashSet<string> NoCacheFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "index.html",
        "sw.js",
        "manifest.webmanifest",
        "registerSW.js",
    };

    // Path prefixes owned by the server. An unknown path under one of them is a real 404, never the SPA: otherwise a
    // probe or a client would get 200 and HTML. /dev, /health, /alive and /openapi only exist in Development. /mcp, /oauth and /.well-known are S9's.
    private static readonly string[] ServerPrefixes = ["api", "auth", "banking", "mcp", "oauth", ".well-known", "dev", "health", "alive", "openapi"];

    private static readonly StaticFileOptions SpaFileOptions = new()
    {
        OnPrepareResponse = context =>
        {
            if (NoCacheFiles.Contains(context.File.Name))
            {
                context.Context.Response.Headers.CacheControl = "no-cache";
            }
        },
    };

    public static WebApplication UseSpaStaticFiles(this WebApplication app)
    {
        app.UseDefaultFiles();
        app.UseStaticFiles(SpaFileOptions);

        return app;
    }

    /// <summary>Unknown server paths are 404s; every other unmatched path is a client-side route and gets <c>index.html</c>.</summary>
    public static WebApplication MapSpaFallback(this WebApplication app)
    {
        foreach (var prefix in ServerPrefixes)
        {
            // The fallback authorization policy needs a family member; an unknown server path must stay a plain 404 for everyone.
            app.MapFallback($"/{prefix}/{{**path}}", () => Results.NotFound()).AllowAnonymous();
        }

        // Same options as the static files, so index.html served as a fallback is also marked no-cache.
        app.MapFallbackToFile("index.html", SpaFileOptions).AllowAnonymous();

        return app;
    }
}

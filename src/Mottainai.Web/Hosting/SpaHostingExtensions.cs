namespace Mottainai.Web.Hosting;

/// <summary>Serves the built SPA from <c>wwwroot</c> (same origin as the API, so no CORS).</summary>
public static class SpaHostingExtensions
{
    // The service worker, its manifest and the entry document must always be revalidated so a new deploy is picked up.
    private static readonly HashSet<string> NoCacheFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "index.html",
        "sw.js",
        "manifest.webmanifest",
        "registerSW.js",
    };

    public static WebApplication UseSpaStaticFiles(this WebApplication app)
    {
        app.UseDefaultFiles();
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = context =>
            {
                if (NoCacheFiles.Contains(context.File.Name))
                {
                    context.Context.Response.Headers.CacheControl = "no-cache";
                }
            },
        });

        return app;
    }

    /// <summary>
    /// Unknown <c>/api/*</c> and <c>/banking/*</c> paths are real 404s; every other unmatched path is a client-side
    /// route and gets <c>index.html</c>.
    /// </summary>
    public static WebApplication MapSpaFallback(this WebApplication app)
    {
        app.MapFallback("/api/{**path}", () => Results.NotFound());
        app.MapFallback("/banking/{**path}", () => Results.NotFound());
        app.MapFallbackToFile("index.html");

        return app;
    }
}

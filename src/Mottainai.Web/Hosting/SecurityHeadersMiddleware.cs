namespace Mottainai.Web.Hosting;

/// <summary>
/// Baseline response headers (S9). The consent page and the sign-in page must not be framable and the SPA runs only its own scripts, so a hostile page
/// cannot overlay the consent button and an injected script cannot run. Added before the response starts and never overwrites a header an endpoint set
/// on purpose (the bank callback sets its own <c>Referrer-Policy</c>).
/// <para>
/// Neither <c>script-src</c> nor <c>style-src</c> allows inline code (S11): the built <c>index.html</c> has no inline script or style, the service worker
/// registration is an external file, and React and Recharts set styles through the CSSOM, which CSP does not restrict. Do not add a <c>&lt;style&gt;</c> element
/// (shadcn's <c>ChartStyle</c> is gone) or an inline script; a nonce is not an option because the service worker precaches <c>index.html</c>. <c>img-src</c> allows any https image because the bank picker shows each bank's logo from the provider's own host (an image
/// cannot run code; nothing else loads from a remote origin).
/// </para>
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    private const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data: https:; connect-src 'self'; worker-src 'self'; "
        + "manifest-src 'self'; frame-ancestors 'none'; form-action 'self'; base-uri 'none'; object-src 'none'";

    // COOP severs window.opener. A sign-in or consent window that a client opened (Claude's, or a provider's popup) must keep it to finish the flow.
    private static bool KeepsOpener(PathString path) =>
        path.StartsWithSegments("/login") || path.StartsWithSegments("/consent") || path.StartsWithSegments("/auth") || path.StartsWithSegments("/oauth");

    public Task InvokeAsync(HttpContext context)
    {
        // Read now: the SPA fallback rewrites Request.Path to /index.html before the response starts.
        var keepsOpener = KeepsOpener(context.Request.Path);

        context.Response.OnStarting(static state =>
        {
            var (httpContext, opener) = ((HttpContext, bool))state;
            var headers = httpContext.Response.Headers;
            headers.TryAdd("Content-Security-Policy", ContentSecurityPolicy);
            headers.TryAdd("X-Content-Type-Options", "nosniff");
            headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
            headers.TryAdd("Permissions-Policy", "camera=(), microphone=(), geolocation=(), payment=()");
            headers.TryAdd("Cross-Origin-Resource-Policy", "same-origin");
            if (!opener)
            {
                headers.TryAdd("Cross-Origin-Opener-Policy", "same-origin");
            }
            return Task.CompletedTask;
        }, (context, keepsOpener));

        return next(context);
    }
}

namespace Mottainai.Web.Hosting;

/// <summary>
/// Baseline response headers (S9). The consent page and the sign-in page must not be framable and the SPA runs only its own scripts, so a hostile page
/// cannot overlay the consent button and an injected script cannot run. Added before the response starts and never overwrites a header an endpoint set
/// on purpose (the bank callback sets its own <c>Referrer-Policy</c>).
/// <para>
/// <c>style-src 'unsafe-inline'</c> is for the inline style attributes of Radix components; <c>script-src 'self'</c> holds because the built
/// <c>index.html</c> has no inline script and the service worker registration is an external file. S10's PWA work must keep it that way. <c>img-src</c> allows any https image because the bank picker shows each bank's logo from the provider's own host (an image
/// cannot run code; nothing else loads from a remote origin).
/// </para>
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    private const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: https:; connect-src 'self'; worker-src 'self'; "
        + "manifest-src 'self'; frame-ancestors 'none'; form-action 'self'; base-uri 'none'; object-src 'none'";

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(static state =>
        {
            var headers = ((HttpContext)state).Response.Headers;
            headers.TryAdd("Content-Security-Policy", ContentSecurityPolicy);
            headers.TryAdd("X-Content-Type-Options", "nosniff");
            headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
            headers.TryAdd("Permissions-Policy", "camera=(), microphone=(), geolocation=(), payment=()");
            return Task.CompletedTask;
        }, context);

        return next(context);
    }
}

using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.Web.Hosting;

/// <summary>
/// First two layers of CSRF protection for state-changing requests under <c>/api</c> and <c>/auth</c> (the third, the antiforgery token, is an MVC filter).
/// (1) The browser says where the request came from: <c>Sec-Fetch-Site</c> must be <c>same-origin</c> and <c>Origin</c> must be this site's public origin; at
/// least one of them must be present. (2) The custom header <c>X-Mottainai-Request</c> must be there: a page of another site cannot add it without a CORS
/// preflight, which this app never approves. GET, HEAD and OPTIONS are not checked: they have no side effects here.
/// </summary>
public sealed class CsrfProtectionMiddleware(RequestDelegate next, IOptions<AuthOptions> options)
{
    private static readonly HashSet<string> SafeMethods = new(StringComparer.OrdinalIgnoreCase) { "GET", "HEAD", "OPTIONS", "TRACE" };

    public async Task InvokeAsync(HttpContext context)
    {
        if (!SafeMethods.Contains(context.Request.Method) && IsProtectedPath(context.Request.Path))
        {
            if (!OriginIsOurs(context.Request))
            {
                await ProblemResponses.WriteAsync(context, StatusCodes.Status403Forbidden, "csrf-origin");
                return;
            }

            if (!context.Request.Headers.ContainsKey(AuthSchemes.RequestHeaderName))
            {
                await ProblemResponses.WriteAsync(context, StatusCodes.Status403Forbidden, "csrf-header");
                return;
            }
        }

        await next(context);
    }

    private static bool IsProtectedPath(PathString path) => path.StartsWithSegments("/api") || path.StartsWithSegments("/auth");

    private bool OriginIsOurs(HttpRequest request)
    {
        var fetchSite = request.Headers["Sec-Fetch-Site"].ToString();
        var origin = request.Headers.Origin.ToString();
        if (fetchSite.Length == 0 && origin.Length == 0)
        {
            return false;
        }

        if (fetchSite.Length > 0 && !string.Equals(fetchSite, "same-origin", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (origin.Length == 0)
        {
            return true;
        }

        var expected = string.IsNullOrWhiteSpace(options.Value.PublicOrigin) ? $"{request.Scheme}://{request.Host}" : options.Value.PublicOrigin.TrimEnd('/');
        return string.Equals(origin, expected, StringComparison.OrdinalIgnoreCase);
    }
}

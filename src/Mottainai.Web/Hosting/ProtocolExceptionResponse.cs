using System.Diagnostics;

namespace Mottainai.Web.Hosting;

/// <summary>
/// The exception handler of <c>/mcp</c>, <c>/oauth</c> and <c>/.well-known</c> in every environment. The Development exception page echoes the request,
/// <c>Authorization: Bearer</c> included, so these paths get a fixed body with a trace id instead.
/// </summary>
public static class ProtocolExceptionResponse
{
    public static bool AppliesTo(HttpContext context)
    {
        var path = context.Request.Path;
        return path.StartsWithSegments("/mcp") || path.StartsWithSegments("/oauth") || path.StartsWithSegments("/.well-known");
    }

    public static Task WriteAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.Headers.CacheControl = "no-store";
        return context.Response.WriteAsJsonAsync(new { error = "internal-error", traceId = Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier });
    }
}

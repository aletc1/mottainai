namespace Mottainai.Web.Hosting;

/// <summary>
/// <c>/api</c> and <c>/auth</c> belong to the browser session and accept no bearer token at all (ADR 0014): an access token issued to an MCP client is
/// only good for <c>/mcp</c>. The cookie scheme would ignore the header anyway; refusing it makes the rule explicit, testable, and keeps a future
/// default-scheme change from silently opening the REST API to MCP tokens.
/// </summary>
public sealed class BearerRejectionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path;
        if ((path.StartsWithSegments("/api") || path.StartsWithSegments("/auth"))
            && context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            await ProblemResponses.WriteAsync(context, StatusCodes.Status401Unauthorized, "bearer-not-accepted");
            return;
        }

        await next(context);
    }
}

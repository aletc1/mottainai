using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.OAuth;
using Mottainai.Web.Infrastructure.Authentication;
using Mottainai.Web.Infrastructure.OAuth;
using OpenIddict.Validation.AspNetCore;

namespace Mottainai.Web.Mcp;

/// <summary>
/// The only gate to <c>/mcp</c> (ADR 0014). It accepts a bearer token and nothing else (the session cookie is ignored here, as bearer tokens are ignored on
/// <c>/api</c>), checks that the token was issued for this resource, that it carries a finance scope and a tenant, and that its connection has not been revoked,
/// and then replaces <c>HttpContext.User</c> with a principal made only of what the token proved. The tenant is the one bound at consent: it is never derived.
/// Limits come before the database check. Kill switch off: a plain 404, no challenge, so nothing hints that an endpoint exists.
/// </summary>
public sealed class McpRequestGuardMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IOptions<McpOptions> options, McpUrls urls, IMcpGrantStatus grants, McpRateLimits limits)
    {
        if (!context.Request.Path.StartsWithSegments("/mcp"))
        {
            await next(context);
            return;
        }

        if (!options.Value.Enabled)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var result = await context.AuthenticateAsync(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
        if (result.Principal is null || !result.Succeeded)
        {
            await McpChallenge.WriteAsync(context, urls, StatusCodes.Status401Unauthorized, result.None ? null : "invalid_token", result.None ? null : "The access token is invalid or expired.");
            return;
        }

        var token = result.Principal;
        if (!McpClaims.Audiences(token).Any(audience => McpUrls.SameResource(audience, urls.Resource)))
        {
            await McpChallenge.WriteAsync(context, urls, StatusCodes.Status401Unauthorized, "invalid_token", "The access token was not issued for this resource.");
            return;
        }

        var scopes = McpClaims.Scopes(token).Where(McpScopes.IsKnown).ToList();
        if (!scopes.Contains(McpScopes.Read) && !scopes.Contains(McpScopes.Write))
        {
            await McpChallenge.WriteAsync(context, urls, StatusCodes.Status403Forbidden, "insufficient_scope", "The access token carries no finance scope.");
            return;
        }

        var authorizationId = token.FindFirst(OpenIddict.Abstractions.OpenIddictConstants.Claims.Private.AuthorizationId)?.Value;
        if (!Guid.TryParse(token.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? token.FindFirst(OpenIddict.Abstractions.OpenIddictConstants.Claims.Subject)?.Value, out var userId)
            || !Guid.TryParse(token.FindFirst(AuthClaims.TenantId)?.Value, out var tenantId)
            || string.IsNullOrEmpty(authorizationId))
        {
            await McpChallenge.WriteAsync(context, urls, StatusCodes.Status401Unauthorized, "invalid_token", "The access token is not bound to a family. Connect again.");
            return;
        }

        // Concurrency first, held until the response is written; then the windows. Before the database check, so a flood is stopped before it costs a query.
        using var admission = await limits.AdmitAsync(authorizationId, userId, context.RequestAborted);
        if (!admission.Admitted)
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers.RetryAfter = admission.RetryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
            context.Response.Headers.CacheControl = "no-store";
            await context.Response.WriteAsJsonAsync(new { error = "rate_limited", error_description = "Too many calls. Wait and retry." });
            return;
        }

        if (!await grants.IsActiveAsync(authorizationId, context.RequestAborted))
        {
            await McpChallenge.WriteAsync(context, urls, StatusCodes.Status401Unauthorized, "invalid_token", "This connection was revoked. Connect again.");
            return;
        }

        var identity = new ClaimsIdentity(McpClaims.AuthenticationType);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, userId.ToString("D")));
        identity.AddClaim(new Claim(AuthClaims.TenantId, tenantId.ToString("D")));
        identity.AddClaim(new Claim(McpClaims.AuthorizationId, authorizationId));
        identity.AddClaim(new Claim(McpClaims.ClientId, McpClaims.ClientIdOf(token) ?? "unknown"));
        foreach (var scope in scopes)
        {
            identity.AddClaim(new Claim(McpClaims.Scope, scope));
        }

        context.User = new ClaimsPrincipal(identity);
        await next(context);
    }
}

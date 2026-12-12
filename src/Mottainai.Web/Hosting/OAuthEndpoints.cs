using System.Collections.Immutable;
using System.Text.Json;
using System.Security.Claims;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.OAuth;
using Mottainai.Web.Infrastructure.Authentication;
using Mottainai.Web.Infrastructure.OAuth;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Mottainai.Web.Hosting;

/// <summary>
/// The endpoints OpenIddict hands to us in passthrough mode, plus the protected-resource metadata. Minimal APIs on purpose: the global MVC antiforgery filter
/// would refuse a server-to-server <c>POST /oauth/token</c>, and these endpoints have their own protections (PKCE, single-use codes and tickets).
/// </summary>
public static class OAuthEndpoints
{
    private static readonly string[] ServerScopes = [McpScopes.Read, McpScopes.Write];

    private static readonly string[] BearerMethods = ["header"];

    private static readonly string[] CodeGrants = ["authorization_code"];

    private static readonly string[] RefreshGrants = ["authorization_code", "refresh_token"];

    private static readonly string[] CodeResponse = ["code"];

    public static WebApplication MapOAuthEndpoints(this WebApplication app)
    {
        app.MapGet("/oauth/authorize", AuthorizeAsync).AllowAnonymous();
        app.MapPost("/oauth/token", TokenAsync).AllowAnonymous();
        app.MapPost("/oauth/register", RegisterAsync).AllowAnonymous();
        app.MapGet("/.well-known/oauth-protected-resource", ProtectedResourceMetadata).AllowAnonymous();
        app.MapGet("/.well-known/oauth-protected-resource/mcp", ProtectedResourceMetadata).AllowAnonymous();
        return app;
    }

    private static async Task<IResult> RegisterAsync(HttpContext context, IOptions<McpOptions> options, DynamicClientRegistrar registrar)
    {
        if (!options.Value.Enabled)
        {
            return Results.NotFound();
        }

        context.Response.Headers.CacheControl = "no-store";
        if (!context.Request.HasJsonContentType() || context.Request.ContentLength > DynamicClientRegistrar.MaxBodyBytes)
        {
            return RegistrationError("invalid_client_metadata", "request-not-acceptable");
        }

        JsonDocument json;
        try
        {
            using var buffer = new MemoryStream();
            var chunk = new byte[4096];
            int read;
            while ((read = await context.Request.Body.ReadAsync(chunk, context.RequestAborted)) > 0)
            {
                if (buffer.Length + read > DynamicClientRegistrar.MaxBodyBytes)
                {
                    return RegistrationError("invalid_client_metadata", "request-too-large");
                }

                buffer.Write(chunk, 0, read);
            }

            json = JsonDocument.Parse(buffer.ToArray());
        }
        catch (JsonException)
        {
            return RegistrationError("invalid_client_metadata", "invalid-json");
        }

        using (json)
        {
            var result = await registrar.RegisterAsync(json.RootElement, context.RequestAborted);
            if (result.RateLimited)
            {
                context.Response.Headers.RetryAfter = "3600";
                return Results.Json(new { error = result.Error, error_description = result.Description }, statusCode: StatusCodes.Status429TooManyRequests);
            }

            if (result.Document is not { } document)
            {
                return RegistrationError(result.Error!, result.Description!);
            }

            return Results.Json(new
            {
                client_id = result.ClientId,
                client_id_issued_at = result.IssuedAt.ToUnixTimeSeconds(),
                client_name = document.Name,
                redirect_uris = document.RedirectUris.Select(u => u.OriginalString),
                grant_types = document.RefreshToken ? RefreshGrants : CodeGrants,
                response_types = CodeResponse,
                token_endpoint_auth_method = "none",
                scope = string.Join(' ', document.Scopes),
            }, statusCode: StatusCodes.Status201Created);
        }
    }

    private static IResult RegistrationError(string error, string description) =>
        Results.Json(new { error, error_description = description }, statusCode: StatusCodes.Status400BadRequest);

    private static IResult ProtectedResourceMetadata(IOptions<McpOptions> options, McpUrls urls)
    {
        if (!options.Value.Enabled)
        {
            return Results.NotFound();
        }

        return Results.Json(new
        {
            resource = urls.Resource,
            authorization_servers = new[] { urls.Issuer },
            scopes_supported = ServerScopes,
            bearer_methods_supported = BearerMethods,
            resource_name = "Mottainai family finance",
        }, statusCode: StatusCodes.Status200OK);
    }

    private static async Task<IResult> AuthorizeAsync(
        HttpContext context,
        IOptions<McpOptions> options,
        McpUrls urls,
        ICurrentUser current,
        IConsentTickets tickets,
        ConsentTicketCookie ticketCookie,
        IOpenIddictApplicationManager applications,
        IOpenIddictAuthorizationManager authorizations,
        IAppDbContext db,
        TimeProvider clock)
    {
        var request = context.GetOpenIddictServerRequest() ?? throw new InvalidOperationException("The OpenIddict request cannot be retrieved.");
        if (!options.Value.Enabled)
        {
            return Refuse(Errors.InvalidClient, "MCP connections are switched off.");
        }

        var self = context.Request.PathBase + context.Request.Path + context.Request.QueryString;
        var session = await context.AuthenticateAsync(AuthSchemes.Cookie);
        if (!session.Succeeded)
        {
            // The person signs in through S4 (Google or Microsoft) and comes back to this very request.
            return request.HasPromptValue(PromptValues.None)
                ? Refuse(Errors.LoginRequired, "The person must sign in first.")
                : Results.Redirect("/login?returnUrl=" + Uri.EscapeDataString(self));
        }

        if (current.UserId is not { } userId || current.TenantId is not { } tenantId)
        {
            return Refuse(Errors.AccessDenied, "The signed-in person belongs to no family.");
        }

        var ticketValue = ticketCookie.Read(context.Request);
        ticketCookie.Delete(context.Response);
        var requested = request.GetScopes().ToList();
        var grant = ticketValue is null ? null : await tickets.ConsumeAsync(ticketValue, context.RequestAborted);
        if (grant is null || !Matches(grant, userId, tenantId, request))
        {
            return request.HasPromptValue(PromptValues.None)
                ? Refuse(Errors.ConsentRequired, "The person must approve this connection first.")
                : Results.Redirect("/consent?request=" + Uri.EscapeDataString(self));
        }

        var granted = grant.Scopes.Where(requested.Contains).Where(McpScopes.IsKnown).Distinct(StringComparer.Ordinal).ToImmutableArray();
        if (!granted.Contains(McpScopes.Read))
        {
            return Refuse(Errors.AccessDenied, "Read access is mandatory for a connection.");
        }

        var application = await applications.FindByClientIdAsync(request.ClientId!, context.RequestAborted)
            ?? throw new InvalidOperationException("The client was validated by OpenIddict and cannot disappear in between.");

        var identity = new ClaimsIdentity(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, Claims.Name, Claims.Role);
        identity.SetClaim(Claims.Subject, userId.ToString("D"));
        identity.SetClaim(AuthClaims.TenantId, tenantId.ToString("D"));
        var principal = new ClaimsPrincipal(identity);
        principal.SetScopes(granted);
        principal.SetResources(urls.Resource);

        // One authorisation per consent: each connection can be revoked on its own.
        var authorization = await authorizations.CreateAsync(
            principal, userId.ToString("D"), (await applications.GetIdAsync(application, context.RequestAborted))!, AuthorizationTypes.Permanent, granted, context.RequestAborted);
        principal.SetAuthorizationId(await authorizations.GetIdAsync(authorization, context.RequestAborted));

        // Only the access token needs the subject and the tenant. The refresh token keeps the whole principal.
        principal.SetDestinations(claim => claim.Type is Claims.Subject or AuthClaims.TenantId ? [Destinations.AccessToken] : []);

        db.AuditLog.Add(AuditEntries.Create(userId, "mcp.consent.granted", clock.GetUtcNow(), "mcp_connection", principal.GetAuthorizationId(),
            new { origin = "Mcp", client = ClientLabel(request.ClientId!), scopes = granted }));
        await db.SaveChangesAsync(context.RequestAborted);

        return Results.SignIn(principal, authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    private static async Task<IResult> TokenAsync(HttpContext context, IOptions<McpOptions> options, McpUrls urls, IMcpMembership membership)
    {
        var request = context.GetOpenIddictServerRequest() ?? throw new InvalidOperationException("The OpenIddict request cannot be retrieved.");
        if (!request.IsAuthorizationCodeGrantType() && !request.IsRefreshTokenGrantType())
        {
            return Refuse(Errors.UnsupportedGrantType, "Only the authorization code and refresh token grants are supported.");
        }

        var result = await context.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        var principal = result.Principal;
        if (principal is null)
        {
            return Refuse(Errors.InvalidGrant, "The grant is not valid.");
        }

        // The tenant claim was fixed at consent and is copied as it is. What is re-proven here, uncached, is that the person still belongs to it (ADR 0015).
        if (!options.Value.Enabled
            || !Guid.TryParse(principal.GetClaim(Claims.Subject), out var userId)
            || !Guid.TryParse(principal.GetClaim(AuthClaims.TenantId), out var tenantId)
            || string.IsNullOrEmpty(principal.GetAuthorizationId())
            || !await membership.IsMemberAsync(userId, tenantId, context.RequestAborted))
        {
            return Refuse(Errors.InvalidGrant, "This connection is no longer valid. Connect again.");
        }

        principal.SetResources(urls.Resource);
        return Results.SignIn(principal, authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    private static bool Matches(ConsentGrant grant, Guid userId, Guid tenantId, OpenIddictRequest request) =>
        grant.UserId == userId
        && grant.TenantId == tenantId
        && string.Equals(grant.ClientId, request.ClientId, StringComparison.Ordinal)
        && string.Equals(grant.RedirectUri, request.RedirectUri, StringComparison.Ordinal)
        && string.Equals(grant.CodeChallenge, request.CodeChallenge, StringComparison.Ordinal);

    // The audit names the client by host (a metadata document URL) or id (a registered client), never the whole URL.
    private static string ClientLabel(string clientId) =>
        Uri.TryCreate(clientId, UriKind.Absolute, out var uri) ? uri.Host : clientId;

    private static IResult Refuse(string error, string description) =>
        Results.Forbid(
            new AuthenticationProperties(new Dictionary<string, string?>
            {
                [OpenIddictServerAspNetCoreConstants.Properties.Error] = error,
                [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = description,
            }),
            [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
}

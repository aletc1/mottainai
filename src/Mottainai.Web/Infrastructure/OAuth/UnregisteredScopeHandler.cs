using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// A client registered before a scope existed (a dynamic registration, which is never refreshed) has no permission for it, and OpenIddict would refuse the whole
/// authorisation request for asking. Claude asks for every scope the server advertises, so after a release that adds scopes an old registration could never
/// reconnect. This drops the scopes that were added after the first registrations (<see cref="McpScopes.AddedLater"/>) when the client has no permission for them, before OpenIddict
/// checks them: it reconnects with what it registered, and never with more (the consent screen only offers what the client registered too). The original scopes stay strict: a client
/// that registered read-only and asks for write is still refused. It runs right before <c>ValidateScopePermissions</c>; a test pins that against OpenIddict's descriptors.
/// </summary>
public sealed class UnregisteredScopeHandler(IOpenIddictApplicationManager applications) : IOpenIddictServerHandler<OpenIddictServerEvents.ValidateAuthorizationRequestContext>
{
    public async ValueTask HandleAsync(OpenIddictServerEvents.ValidateAuthorizationRequestContext context)
    {
        if (context.ClientId is null || string.IsNullOrEmpty(context.Request.Scope))
        {
            return;
        }

        var application = await applications.FindByClientIdAsync(context.ClientId);
        if (application is null)
        {
            return;
        }

        var permissions = await applications.GetPermissionsAsync(application);
        var requested = context.Request.GetScopes();
        var kept = requested.Where(scope => !McpScopes.AddedLater.Contains(scope, StringComparer.Ordinal) || permissions.Contains(Permissions.Prefixes.Scope + scope)).ToList();
        if (kept.Count != requested.Length && kept.Count > 0)
        {
            context.Request.Scope = string.Join(' ', kept);
        }
    }
}

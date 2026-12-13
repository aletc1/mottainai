using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// Revoking any token of an MCP connection (<c>/oauth/revoke</c>) ends the whole connection: the authorisation and every token under it, the access token
/// included. An access token is a signed JWT that would otherwise keep working until it expires (Trustalia's postmortem), and the guard checks the
/// authorisation on every call.
/// </summary>
public sealed class RevokeWholeAuthorizationHandler(IOpenIddictAuthorizationManager authorizations, IOpenIddictTokenManager tokens)
    : IOpenIddictServerHandler<OpenIddictServerEvents.HandleRevocationRequestContext>
{
    public async ValueTask HandleAsync(OpenIddictServerEvents.HandleRevocationRequestContext context)
    {
        var authorizationId = context.GenericTokenPrincipal?.GetAuthorizationId();
        if (string.IsNullOrEmpty(authorizationId))
        {
            return;
        }

        var authorization = await authorizations.FindByIdAsync(authorizationId);
        if (authorization is not null)
        {
            await authorizations.TryRevokeAsync(authorization);
        }

        await tokens.RevokeByAuthorizationIdAsync(authorizationId);
    }
}

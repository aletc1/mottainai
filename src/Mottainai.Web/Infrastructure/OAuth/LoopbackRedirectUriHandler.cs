using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// Replaces OpenIddict's own redirect-URI check: exact ordinal matching, except that a loopback <c>http</c> URI (RFC 8252, what Claude Code uses on an
/// ephemeral port) matches on any port. Anything else, in particular a different path or host, is refused.
/// </summary>
public sealed class LoopbackRedirectUriHandler(IOpenIddictApplicationManager applications) : IOpenIddictServerHandler<OpenIddictServerEvents.ValidateAuthorizationRequestContext>
{
    public async ValueTask HandleAsync(OpenIddictServerEvents.ValidateAuthorizationRequestContext context)
    {
        var requested = context.Request.RedirectUri;
        if (string.IsNullOrEmpty(requested) || context.ClientId is null)
        {
            context.Reject(Errors.InvalidRequest, "The mandatory 'redirect_uri' parameter is missing.");
            return;
        }

        var application = await applications.FindByClientIdAsync(context.ClientId);
        if (application is null)
        {
            context.Reject(Errors.InvalidClient, "The specified 'client_id' is not valid.");
            return;
        }

        var registered = await applications.GetRedirectUrisAsync(application);
        if (!registered.Any(uri => Matches(uri, requested)))
        {
            context.Reject(Errors.InvalidRequest, "The specified 'redirect_uri' is not valid for this client application.");
        }
    }

    public static bool Matches(string registered, string requested)
    {
        if (string.Equals(registered, requested, StringComparison.Ordinal))
        {
            return true;
        }

        return Uri.TryCreate(registered, UriKind.Absolute, out var a) && Uri.TryCreate(requested, UriKind.Absolute, out var b)
            && IsLoopbackHttp(a) && IsLoopbackHttp(b)
            && string.Equals(a.Host, b.Host, StringComparison.OrdinalIgnoreCase)
            && string.Equals(a.AbsolutePath, b.AbsolutePath, StringComparison.Ordinal)
            && string.Equals(a.Query, b.Query, StringComparison.Ordinal);
    }

    private static bool IsLoopbackHttp(Uri uri) =>
        uri.Scheme == Uri.UriSchemeHttp && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0 && (uri.Host is "localhost" or "127.0.0.1" or "[::1]");
}

using System.Web;

namespace Mottainai.Web.Application.OAuth;

/// <summary>
/// The authorisation request the consent screen is about, as the SPA hands it back: a LOCAL <c>/oauth/authorize?...</c> URL. Everything the consent ticket will be
/// bound to (client, redirect URI, PKCE challenge) is read from it here, on the server, and the SPA is only ever sent back to this same local URL, so a consent can
/// neither be pointed at another site nor be replayed for another request. Strict on purpose: anything unusual is not a request Claude would have made.
/// </summary>
public sealed record McpAuthorizeRequest(string LocalUrl, string ClientId, string RedirectUri, string CodeChallenge, string? State, IReadOnlyList<string> Scopes)
{
    public const string Path = "/oauth/authorize";

    // The same ceiling as the sign-in's return URL: a longer request would be dropped on the way back from signing in.
    private const int MaxLength = 2048;

    public static bool TryParse(string? value, out McpAuthorizeRequest request)
    {
        request = null!;
        if (string.IsNullOrEmpty(value) || value.Length > MaxLength || value.Any(c => c is '\\' or '\r' or '\n' || char.IsControl(c)) || !value.StartsWith(Path + "?", StringComparison.Ordinal))
        {
            return false;
        }

        var query = HttpUtility.ParseQueryString(value[(Path.Length + 1)..]);
        string? Single(string key) => query.GetValues(key) is { Length: 1 } values && !string.IsNullOrWhiteSpace(values[0]) ? values[0] : null;

        var clientId = Single("client_id");
        var redirectUri = Single("redirect_uri");
        var challenge = Single("code_challenge");
        if (Single("response_type") != "code" || Single("code_challenge_method") != "S256" || clientId is null or { Length: > 2048 } || redirectUri is null or { Length: > 2048 }
            || challenge is null or { Length: < 43 or > 128 })
        {
            return false;
        }

        // The optional ones too: a repeated state or scope would be read one way here and another by OpenIddict.
        if (query.GetValues("state")?.Length > 1 || query.GetValues("scope")?.Length > 1)
        {
            return false;
        }

        var state = query.GetValues("state") is { Length: 1 } s ? s[0] : null;
        if (state is { Length: > 512 })
        {
            return false;
        }

        var scopes = (Single("scope") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal).ToList();
        request = new McpAuthorizeRequest(value, clientId, redirectUri, challenge, state, scopes);
        return true;
    }
}

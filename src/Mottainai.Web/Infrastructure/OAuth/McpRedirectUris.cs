namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// Which redirect URIs a client may register (RFC 8252). https with a host, or http on a loopback address (Claude Code listens on an ephemeral port). Private-use
/// schemes (<c>vscode:</c>, <c>cursor:</c>, <c>javascript:</c>, ...) are not accepted at all: Claude's connector callback is https and Claude Code uses loopback, so
/// the extra surface buys nothing here. Matching itself is exact, except for the loopback port (<see cref="LoopbackRedirectUriHandler"/>).
/// </summary>
public static class McpRedirectUris
{
    public const int MaxLength = 2048;

    public const int MaxCount = 32;

    public static bool TryNormalise(string? value, out Uri uri)
    {
        uri = null!;
        if (string.IsNullOrEmpty(value) || value.Length > MaxLength || value.Contains('#') || value.Any(char.IsControl))
        {
            return false;
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out var parsed) || parsed.UserInfo.Length > 0 || parsed.Host.Length == 0)
        {
            return false;
        }

        var allowed = parsed.Scheme == Uri.UriSchemeHttps || (parsed.Scheme == Uri.UriSchemeHttp && IsLoopbackHost(parsed.Host));
        if (!allowed)
        {
            return false;
        }

        uri = parsed;
        return true;
    }

    public static bool IsLoopbackHost(string host) => host is "localhost" or "127.0.0.1" or "[::1]";
}

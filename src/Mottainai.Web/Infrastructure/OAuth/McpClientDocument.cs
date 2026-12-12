using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>What a client says about itself, in a Client ID Metadata Document or a dynamic registration request, after validation.</summary>
public sealed record McpClientDocument(string? ClientId, string Name, IReadOnlyList<Uri> RedirectUris, bool RefreshToken, IReadOnlyList<string> Scopes);

/// <summary>
/// The rules both ways of identifying a client share. The input is controlled by whoever hosts the document or calls the endpoint, so everything is checked and
/// nothing is echoed: a rejection is a fixed technical code. Grant types the server never issues (<c>jwt-bearer</c>, <c>device_code</c>) are tolerated and ignored,
/// not refused: Claude's own document lists <c>jwt-bearer</c> and refusing it locked Claude out of Trustalia.
/// </summary>
public static class McpClientDocuments
{
    private const int MaxNameLength = 100;

    public static bool TryParse(JsonElement root, bool requireName, out McpClientDocument? document, out string error)
    {
        document = null;
        error = string.Empty;

        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "document-not-an-object";
            return false;
        }

        if (root.TryGetProperty("client_secret", out _) || root.TryGetProperty("client_secret_expires_at", out _))
        {
            error = "client-secret-not-allowed";
            return false;
        }

        if (!TryReadRedirectUris(root, out var redirectUris, out error)
            || !TryReadGrantTypes(root, out var refreshToken, out error)
            || !TryReadResponseTypes(root, out error)
            || !TryReadAuthMethod(root, out error)
            || !TryReadScopes(root, out var scopes, out error))
        {
            return false;
        }

        var name = Sanitise(root.TryGetProperty("client_name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null);
        if (name.Length == 0)
        {
            if (requireName)
            {
                error = "client-name-required";
                return false;
            }

            name = "Unnamed application";
        }

        var clientId = root.TryGetProperty("client_id", out var id) && id.ValueKind == JsonValueKind.String ? id.GetString() : null;
        document = new McpClientDocument(clientId, name, redirectUris, refreshToken && scopes.Contains(McpScopes.OfflineAccess), scopes);
        return true;
    }

    /// <summary>Control and format characters (bidirectional overrides included) are removed or turned into spaces, so a name cannot disguise itself on the consent screen.</summary>
    public static string Sanitise(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var ch in value)
        {
            switch (char.GetUnicodeCategory(ch))
            {
                case UnicodeCategory.Control:
                    builder.Append(' ');
                    break;
                case UnicodeCategory.Format:
                case UnicodeCategory.LineSeparator:
                case UnicodeCategory.ParagraphSeparator:
                case UnicodeCategory.PrivateUse:
                    break;
                default:
                    builder.Append(ch);
                    break;
            }
        }

        var cleaned = string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return cleaned.Length <= MaxNameLength ? cleaned : cleaned[..MaxNameLength];
    }

    private static bool TryReadRedirectUris(JsonElement root, out IReadOnlyList<Uri> uris, out string error)
    {
        uris = [];
        error = "invalid-redirect-uri";
        if (!root.TryGetProperty("redirect_uris", out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        var items = array.EnumerateArray().ToList();
        if (items.Count is 0 or > McpRedirectUris.MaxCount)
        {
            return false;
        }

        var result = new List<Uri>();
        foreach (var item in items)
        {
            if (item.ValueKind != JsonValueKind.String || !McpRedirectUris.TryNormalise(item.GetString(), out var uri))
            {
                return false;
            }

            result.Add(uri);
        }

        uris = result.DistinctBy(u => u.OriginalString, StringComparer.Ordinal).ToList();
        error = string.Empty;
        return true;
    }

    private static bool TryReadGrantTypes(JsonElement root, out bool refreshToken, out string error)
    {
        refreshToken = true;
        error = "invalid-grant-types";
        if (!root.TryGetProperty("grant_types", out var array) || array.ValueKind == JsonValueKind.Null)
        {
            error = string.Empty;
            return true;
        }

        if (array.ValueKind != JsonValueKind.Array || array.EnumerateArray().Any(e => e.ValueKind != JsonValueKind.String))
        {
            return false;
        }

        var grants = array.EnumerateArray().Select(e => e.GetString()).ToList();
        if (!grants.Contains("authorization_code"))
        {
            return false;
        }

        refreshToken = grants.Contains("refresh_token");
        error = string.Empty;
        return true;
    }

    private static bool TryReadResponseTypes(JsonElement root, out string error)
    {
        error = string.Empty;
        if (!root.TryGetProperty("response_types", out var array) || array.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (array.ValueKind != JsonValueKind.Array || array.EnumerateArray().Any(e => e.ValueKind != JsonValueKind.String || e.GetString() != "code"))
        {
            error = "invalid-response-types";
            return false;
        }

        return true;
    }

    private static bool TryReadAuthMethod(JsonElement root, out string error)
    {
        error = string.Empty;
        if (!root.TryGetProperty("token_endpoint_auth_method", out var method) || method.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (method.ValueKind != JsonValueKind.String || method.GetString() != "none")
        {
            error = "only-public-clients";
            return false;
        }

        return true;
    }

    private static bool TryReadScopes(JsonElement root, out IReadOnlyList<string> scopes, out string error)
    {
        error = string.Empty;
        scopes = McpScopes.All;
        if (!root.TryGetProperty("scope", out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            error = "invalid-scope";
            return false;
        }

        // Unknown scopes (openid, profile...) are dropped, never granted; a client that asks for nothing we serve has nothing to connect for.
        var known = (value.GetString() ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(McpScopes.IsKnown).Distinct(StringComparer.Ordinal).ToList();
        if (!known.Contains(McpScopes.Read) && !known.Contains(McpScopes.Write))
        {
            error = "no-finance-scope";
            return false;
        }

        scopes = known;
        return true;
    }
}

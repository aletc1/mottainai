using System.Text.Json;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// The OpenIddict application stored for a client we learned about from a metadata document or a registration: a public client, PKCE required, consent explicit,
/// and permissions for exactly what it said it wants (<c>/oauth/authorize</c>, <c>/oauth/token</c>, <c>/oauth/revoke</c>, the code flow, refresh only if listed,
/// its scopes, this server's resource). Nothing here can reach the REST API: a token is only ever issued for <c>/mcp</c>.
/// </summary>
public static class McpDynamicClients
{
    public const string DynamicProperty = "mcp_dynamic";

    public const string SourceProperty = "mcp_source";

    public const string CreatedAtProperty = "mcp_created_at";

    public const string MetadataExpiresAtProperty = "mcp_metadata_expires_at";

    /// <summary>The scopes this server served when the client was stored: a metadata document without a <c>scope</c> field is given all of them, so a release that adds a scope makes its cached row stale.</summary>
    public const string ServerScopesProperty = "mcp_server_scopes";

    public static readonly string CurrentServerScopes = string.Join(' ', McpScopes.All);

    public static OpenIddictApplicationDescriptor Describe(string clientId, McpClientDocument document, string source, McpUrls urls, DateTimeOffset now, DateTimeOffset? metadataExpiresAt)
    {
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = clientId,
            ClientType = ClientTypes.Public,
            ConsentType = ConsentTypes.Explicit,
            DisplayName = document.Name,
        };

        descriptor.Permissions.UnionWith(
        [
            Permissions.Endpoints.Authorization, Permissions.Endpoints.Token, Permissions.Endpoints.Revocation,
            Permissions.GrantTypes.AuthorizationCode, Permissions.ResponseTypes.Code,
            Permissions.Prefixes.Resource + urls.Resource,
        ]);
        if (document.RefreshToken)
        {
            descriptor.Permissions.Add(Permissions.GrantTypes.RefreshToken);
        }

        foreach (var scope in document.Scopes)
        {
            descriptor.Permissions.Add(Permissions.Prefixes.Scope + scope);
        }

        descriptor.Requirements.Add(Requirements.Features.ProofKeyForCodeExchange);
        foreach (var uri in document.RedirectUris)
        {
            descriptor.RedirectUris.Add(uri);
        }

        descriptor.Properties[DynamicProperty] = JsonSerializer.SerializeToElement(true);
        descriptor.Properties[SourceProperty] = JsonSerializer.SerializeToElement(source);
        descriptor.Properties[CreatedAtProperty] = JsonSerializer.SerializeToElement(now);
        descriptor.Properties[ServerScopesProperty] = JsonSerializer.SerializeToElement(CurrentServerScopes);
        if (metadataExpiresAt is { } expires)
        {
            descriptor.Properties[MetadataExpiresAtProperty] = JsonSerializer.SerializeToElement(expires);
        }

        return descriptor;
    }

    public static bool IsDynamic(IReadOnlyDictionary<string, JsonElement> properties) =>
        properties.TryGetValue(DynamicProperty, out var value) && value.ValueKind == JsonValueKind.True;

    /// <summary>Whether the stored client was written by a server that knew the scopes this one knows.</summary>
    public static bool HasCurrentServerScopes(IReadOnlyDictionary<string, JsonElement> properties) =>
        properties.TryGetValue(ServerScopesProperty, out var value) && value.ValueKind == JsonValueKind.String && string.Equals(value.GetString(), CurrentServerScopes, StringComparison.Ordinal);

    public static DateTimeOffset? ReadTime(IReadOnlyDictionary<string, JsonElement> properties, string name) =>
        properties.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.String && value.TryGetDateTimeOffset(out var time) ? time : null;
}

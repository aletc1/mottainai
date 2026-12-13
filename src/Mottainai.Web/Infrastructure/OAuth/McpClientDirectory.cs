using Mottainai.Web.Application.OAuth;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>Resolves a client for the consent screen: fetch or refresh a metadata-document client, then require the requested redirect URI to match what it registered.</summary>
public sealed class McpClientDirectory(ClientIdMetadataDocumentResolver resolver, IOpenIddictApplicationManager applications) : IMcpClientDirectory
{
    public async Task<McpClientInfo?> ResolveAsync(string clientId, string redirectUri, CancellationToken cancellationToken)
    {
        var isDocument = ClientIdMetadataDocumentResolver.IsMetadataDocumentClientId(clientId);
        if (isDocument && !(await resolver.ResolveAsync(clientId, cancellationToken)).Ok)
        {
            return null;
        }

        var application = await applications.FindByClientIdAsync(clientId, cancellationToken);
        if (application is null)
        {
            return null;
        }

        var registered = await applications.GetRedirectUrisAsync(application, cancellationToken);
        if (!registered.Any(uri => LoopbackRedirectUriHandler.Matches(uri, redirectUri)))
        {
            return null;
        }

        var properties = await applications.GetPropertiesAsync(application, cancellationToken);
        var source = properties.TryGetValue(McpDynamicClients.SourceProperty, out var value) ? value.GetString() ?? "registered" : "registered";
        var scopes = (await applications.GetPermissionsAsync(application, cancellationToken))
            .Where(p => p.StartsWith(Permissions.Prefixes.Scope, StringComparison.Ordinal)).Select(p => p[Permissions.Prefixes.Scope.Length..]).ToList();

        return new McpClientInfo(
            clientId,
            await applications.GetDisplayNameAsync(application, cancellationToken) ?? "Unnamed application",
            source,
            isDocument ? new Uri(clientId).Host : null,
            scopes);
    }
}

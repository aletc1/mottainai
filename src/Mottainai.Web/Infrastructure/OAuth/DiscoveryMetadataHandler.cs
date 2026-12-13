using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// What Claude looks for in the authorisation-server metadata: public clients (<c>none</c> among the token endpoint auth methods) and the issuer in the
/// authorisation response (RFC 9207). Claude picks Client ID Metadata Documents when <c>client_id_metadata_document_supported</c> and <c>none</c> are both there,
/// and falls back to Dynamic Client Registration through <c>registration_endpoint</c>.
/// <para>
/// Every endpoint is named from <c>Auth:PublicOrigin</c>. OpenIddict would build the relative ones from the request host, and behind Front Door that is the container's own address:
/// Claude would send the browser to it, where the sign-in cookies of the public site do not exist, and the person would be left on the home screen instead of returning to the client.
/// </para>
/// </summary>
public sealed class DiscoveryMetadataHandler(McpUrls urls) : IOpenIddictServerHandler<OpenIddictServerEvents.HandleConfigurationRequestContext>
{
    public ValueTask HandleAsync(OpenIddictServerEvents.HandleConfigurationRequestContext context)
    {
        context.Metadata["authorization_response_iss_parameter_supported"] = true;
        context.Metadata["client_id_metadata_document_supported"] = true;
        context.Metadata["registration_endpoint"] = urls.RegistrationEndpoint;
        context.AuthorizationEndpoint = new Uri(urls.AuthorizationEndpoint);
        context.TokenEndpoint = new Uri(urls.TokenEndpoint);
        context.RevocationEndpoint = new Uri(urls.RevocationEndpoint);
        context.JsonWebKeySetEndpoint = new Uri(urls.JsonWebKeySetUri);
        context.TokenEndpointAuthenticationMethods.Add(ClientAuthenticationMethods.None);
        return ValueTask.CompletedTask;
    }
}

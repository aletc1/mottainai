using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// What Claude looks for in the authorisation-server metadata: public clients (<c>none</c> among the token endpoint auth methods) and the issuer in the
/// authorisation response (RFC 9207).
/// </summary>
public sealed class DiscoveryMetadataHandler : IOpenIddictServerHandler<OpenIddictServerEvents.HandleConfigurationRequestContext>
{
    public ValueTask HandleAsync(OpenIddictServerEvents.HandleConfigurationRequestContext context)
    {
        context.Metadata["authorization_response_iss_parameter_supported"] = true;
        context.TokenEndpointAuthenticationMethods.Add(ClientAuthenticationMethods.None);
        return ValueTask.CompletedTask;
    }
}

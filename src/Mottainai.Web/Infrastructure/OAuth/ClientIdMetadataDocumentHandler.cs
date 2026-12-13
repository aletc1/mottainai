using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// When <c>client_id</c> is an https URL, fetch its metadata document and create or refresh the client before OpenIddict looks the client up. Order matters: it must
/// run right after the parameter check (<c>ValidateClientIdParameter + 1</c>) and before the client lookup; a test pins it against OpenIddict's own descriptors.
/// </summary>
public sealed class ClientIdMetadataDocumentHandler(ClientIdMetadataDocumentResolver resolver) : IOpenIddictServerHandler<OpenIddictServerEvents.ValidateAuthorizationRequestContext>
{
    public async ValueTask HandleAsync(OpenIddictServerEvents.ValidateAuthorizationRequestContext context)
    {
        if (!ClientIdMetadataDocumentResolver.IsMetadataDocumentClientId(context.ClientId))
        {
            return;
        }

        var result = await resolver.ResolveAsync(context.ClientId!, context.CancellationToken);
        if (!result.Ok)
        {
            context.Reject(Errors.InvalidClient, "The client metadata document was refused: " + result.Reason + ".");
        }
    }
}

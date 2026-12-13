using Mottainai.Web.Application.OAuth;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>An authorisation is usable while OpenIddict says it is valid. One read per call, deliberately uncached (ADR 0014): a missing id fails closed.</summary>
public sealed class McpGrantStatus(IOpenIddictAuthorizationManager authorizations) : IMcpGrantStatus
{
    public async Task<bool> IsActiveAsync(string authorizationId, CancellationToken cancellationToken)
    {
        var authorization = await authorizations.FindByIdAsync(authorizationId, cancellationToken);
        return authorization is not null && await authorizations.HasStatusAsync(authorization, Statuses.Valid, cancellationToken);
    }
}

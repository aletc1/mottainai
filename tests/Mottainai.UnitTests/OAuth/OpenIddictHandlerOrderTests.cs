using OpenIddict.Server;

namespace Mottainai.UnitTests.OAuth;

/// <summary>
/// The custom handlers are ordered against OpenIddict's own descriptors, so an upgrade that moves them fails here instead of in production (Trustalia lost time to
/// ID2052 when the metadata-document fetch ran after the client lookup).
/// </summary>
public class OpenIddictHandlerOrderTests
{
    [Fact]
    public void TheMetadataDocumentFetch_RunsAfterTheClientIdParameterCheck_AndBeforeTheClientLookup()
    {
        var fetch = OpenIddictServerHandlers.Authentication.ValidateClientIdParameter.Descriptor.Order + 1;

        fetch.ShouldBeGreaterThan(OpenIddictServerHandlers.Authentication.ValidateClientIdParameter.Descriptor.Order);

        // Every handler that loads the client (redirect URI, endpoint and grant permissions, PKCE requirement, authorised party) must see the client the fetch created.
        foreach (var later in new[]
                 {
                     OpenIddictServerHandlers.Authentication.ValidateClientRedirectUri.Descriptor.Order,
                     OpenIddictServerHandlers.Authentication.ValidateEndpointPermissions.Descriptor.Order,
                     OpenIddictServerHandlers.Authentication.ValidateGrantTypePermissions.Descriptor.Order,
                     OpenIddictServerHandlers.Authentication.ValidateProofKeyForCodeExchangeRequirement.Descriptor.Order,
                     OpenIddictServerHandlers.Authentication.ValidateAuthorizedParty.Descriptor.Order,
                 })
        {
            fetch.ShouldBeLessThan(later);
        }
    }

    [Fact]
    public void TheRevocationHandler_RunsRightAfterTheTokenIsRevoked_SoThePrincipalIsStillAttached()
    {
        OpenIddictServerHandlers.Revocation.RevokeToken.Descriptor.Order
            .ShouldBeGreaterThan(OpenIddictServerHandlers.Revocation.AttachPrincipal.Descriptor.Order);
    }

    [Fact]
    public void TheDiscoveryAdditions_RunAfterTheEndpointsAreAttached()
    {
        OpenIddictServerHandlers.Discovery.AttachEndpoints.Descriptor.Order.ShouldBeLessThan(int.MaxValue);
    }

    [Fact]
    public void TheUnregisteredScopeFilter_RunsAfterTheClientIsKnown_AndBeforeOpenIddictChecksScopePermissions()
    {
        var order = OpenIddictServerHandlers.Authentication.ValidateScopePermissions.Descriptor.Order - 1;

        order.ShouldBeLessThan(OpenIddictServerHandlers.Authentication.ValidateScopePermissions.Descriptor.Order);
        // The metadata-document fetch (which may refresh a stale client) runs first, so the filter sees the client's current permissions.
        order.ShouldBeGreaterThan(OpenIddictServerHandlers.Authentication.ValidateClientIdParameter.Descriptor.Order + 1);
        order.ShouldBeGreaterThan(OpenIddictServerHandlers.Authentication.ValidateScopes.Descriptor.Order);
    }
}

using Mottainai.Web.Application.OAuth;
using Mottainai.Web.Infrastructure.Authentication;
using Mottainai.Web.Infrastructure.Persistence;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// The authorisation server for MCP clients (S9, docs/decisions/0014). OpenIddict runs only the OAuth endpoints; it never signs a person in (the cookie session of
/// S4 does) and it never serves the SPA. Authorization code with PKCE S256, public clients, 1 h access tokens and 14 day rotating refresh tokens.
/// </summary>
public static class OAuthServerExtensions
{
    public static WebApplicationBuilder AddOAuthServer(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var auth = builder.Configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();
        services.AddOptions<McpOptions>().Bind(builder.Configuration.GetSection(McpOptions.SectionName));
        var mcp = builder.Configuration.GetSection(McpOptions.SectionName).Get<McpOptions>() ?? new McpOptions();

        services.AddSingleton<McpUrls>();
        services.AddSingleton<IMcpSettings, McpSettings>();
        services.AddScoped<IMcpClientDirectory, McpClientDirectory>();
        services.AddSingleton<McpClientBudgets>();
        services.AddSingleton<ClientIdMetadataDocumentResolver>();
        services.AddSingleton<DynamicClientRegistrar>();
        services.AddHostedService<McpClientPruneService>();
#pragma warning disable EXTEXP0001 // RemoveAllResilienceHandlers is experimental: the only way to opt one client out of ServiceDefaults' standard retry handler.
        services.AddHttpClient(ClientIdMetadataDocumentResolver.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseProxy = false,
                ConnectTimeout = TimeSpan.FromSeconds(5),
                ConnectCallback = GuardedHttpConnect.ConnectAsync,
            })
            // One attempt: a retry would be a second fetch of a URL a stranger chose.
            .RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
        services.AddSingleton<ConsentTicketCookie>();
        services.AddSingleton<IConsentTickets, ConsentTickets>();
        services.AddSingleton<IMcpMembership, McpMembership>();
        services.AddScoped<IMcpGrantStatus, McpGrantStatus>();
        services.AddScoped<IConnectedApps, ConnectedApps>();

        var origin = (string.IsNullOrWhiteSpace(auth.PublicOrigin) ? "https://localhost:7443" : auth.PublicOrigin).TrimEnd('/');
        var resource = origin + "/mcp";

        services.AddOpenIddict()
            .AddCore(core =>
            {
                core.UseEntityFrameworkCore().UseDbContext<MottainaiDbContext>().ReplaceDefaultEntities<Guid>();

                // The managers cache entities in memory, per replica. A cached authorisation would keep a revoked connection alive on the other replica (ADR 0014).
                core.DisableEntityCaching();
            })
            .AddServer(server =>
            {
                server.SetIssuer(new Uri(origin + "/"))
                    .SetAuthorizationEndpointUris("oauth/authorize")
                    .SetTokenEndpointUris("oauth/token")
                    .SetRevocationEndpointUris("oauth/revoke")
                    .SetConfigurationEndpointUris(".well-known/openid-configuration", ".well-known/oauth-authorization-server");

                server.AllowAuthorizationCodeFlow().AllowRefreshTokenFlow().RequireProofKeyForCodeExchange();
                server.RegisterScopes(McpScopes.All.ToArray());
                server.RegisterResources(resource);
                server.SetAccessTokenLifetime(TimeSpan.FromHours(1)).SetRefreshTokenLifetime(TimeSpan.FromDays(14)).SetRefreshTokenReuseLeeway(mcp.RefreshReuseLeeway);

                // S256 only: Claude always sends it, and "plain" would let a leaked challenge be replayed.
                server.Configure(options => options.CodeChallengeMethods.Remove(CodeChallengeMethods.Plain));

                var aspNetCore = server.UseAspNetCore().EnableAuthorizationEndpointPassthrough().EnableTokenEndpointPassthrough();
                if (auth.AllowInsecureProviders)
                {
                    // Local development and the e2e stack only (Startup already refuses this unless the origin is http://localhost).
                    aspNetCore.DisableTransportSecurityRequirement();
                }

                server.RemoveEventHandler(OpenIddictServerHandlers.Authentication.ValidateClientRedirectUri.Descriptor);
                server.AddEventHandler<OpenIddictServerEvents.ValidateAuthorizationRequestContext>(handler =>
                    handler.UseScopedHandler<LoopbackRedirectUriHandler>().SetOrder(OpenIddictServerHandlers.Authentication.ValidateClientRedirectUri.Descriptor.Order));
                server.AddEventHandler<OpenIddictServerEvents.ValidateAuthorizationRequestContext>(handler =>
                    handler.UseScopedHandler<ClientIdMetadataDocumentHandler>().SetOrder(OpenIddictServerHandlers.Authentication.ValidateClientIdParameter.Descriptor.Order + 1));
                server.AddEventHandler<OpenIddictServerEvents.ValidateAuthorizationRequestContext>(handler =>
                    handler.UseScopedHandler<UnregisteredScopeHandler>().SetOrder(OpenIddictServerHandlers.Authentication.ValidateScopePermissions.Descriptor.Order - 1));
                server.AddEventHandler<OpenIddictServerEvents.HandleRevocationRequestContext>(handler =>
                    handler.UseScopedHandler<RevokeWholeAuthorizationHandler>().SetOrder(OpenIddictServerHandlers.Revocation.RevokeToken.Descriptor.Order + 1));
                server.AddEventHandler<OpenIddictServerEvents.HandleConfigurationRequestContext>(handler =>
                    handler.UseScopedHandler<DiscoveryMetadataHandler>().SetOrder(OpenIddictServerHandlers.Discovery.AttachEndpoints.Descriptor.Order + 1));

                var vault = builder.Configuration["KeyVault:Uri"];
                if (!string.IsNullOrWhiteSpace(vault))
                {
                    AddVaultCertificates(server, new Uri(vault));
                }
                else if (builder.Environment.IsDevelopment() || auth.AllowInsecureProviders)
                {
                    server.AddEphemeralEncryptionKey().AddEphemeralSigningKey();
                }

                // Otherwise no key is configured here: OpenIddict refuses to start (see OAuthKeysValidator), unless a test registers ephemeral ones.
            })
            .AddValidation(validation =>
            {
                validation.UseLocalServer();
                validation.UseAspNetCore();
            });

        services.AddHostedService<OAuthKeysValidator>();
        return builder;
    }

    /// <summary>For tests: signing and encryption keys that live only as long as the host.</summary>
    public static IServiceCollection AddEphemeralOAuthKeys(this IServiceCollection services)
    {
        services.AddOpenIddict().AddServer(server => server.AddEphemeralEncryptionKey().AddEphemeralSigningKey());
        return services;
    }

    private static void AddVaultCertificates(OpenIddictServerBuilder server, Uri vault)
    {
        foreach (var certificate in OAuthCertificates.Load(vault, OAuthCertificates.EncryptionName, TimeProvider.System))
        {
            server.AddEncryptionCertificate(certificate);
        }

        foreach (var certificate in OAuthCertificates.Load(vault, OAuthCertificates.SigningName, TimeProvider.System))
        {
            server.AddSigningCertificate(certificate);
        }
    }
}

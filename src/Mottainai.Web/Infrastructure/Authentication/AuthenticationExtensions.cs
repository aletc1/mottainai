using System.Security.Claims;
using Azure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Hosting;
using Mottainai.Web.Infrastructure.Identity;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.Web.Infrastructure.Authentication;

public static class AuthenticationExtensions
{
    /// <summary>
    /// Sign-in with Google and Microsoft (OIDC, BFF) and the server-side session. See docs/decisions/0005-external-identity-providers.md. Must run after
    /// <c>AddIbanHashing</c>, which adds Key Vault to the configuration (the client secrets live there as <c>Auth--...</c>).
    /// </summary>
    public static IHostApplicationBuilder AddAuthenticationAndSessions(this IHostApplicationBuilder builder)
    {
        var services = builder.Services;
        var auth = builder.Configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();
        services.AddOptions<AuthOptions>().Bind(builder.Configuration.GetSection(AuthOptions.SectionName));

        services.AddHttpContextAccessor();
        services.AddSingleton<IAuthSettings, AuthSettings>();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddScoped<IUserAccountStore, UserAccountStore>();
        services.AddScoped<ISessionRevoker, SessionRevoker>();
        services.AddSingleton<IPreTenantLookups, PreTenantLookups>();
        services.AddSingleton<IPlatformAdminQueries, PlatformAdminQueries>();
        services.AddSingleton<PostgresTicketStore>();
        services.AddSingleton<SignInIntentCookie>();

        AddDataProtectionKeys(builder);
        AddAuthorizationPolicies(services);

        // Local development and the end-to-end tests run over plain http://localhost with a mock provider. That is only ever allowed for a localhost origin, so a
        // deployed instance can never be started in this mode by a stray setting.
        if (auth.AllowInsecureProviders && auth.PublicOrigin?.StartsWith("http://localhost", StringComparison.OrdinalIgnoreCase) != true)
        {
            throw new InvalidOperationException("Auth:AllowInsecureProviders is only valid with Auth:PublicOrigin on http://localhost.");
        }

        // Antiforgery: the token comes from GET /auth/csrf and is sent in a header; the cookie is __Host- and Strict. (The framework refuses a Secure antiforgery
        // cookie on a plain-http request, so in the local mode it is a plain Strict cookie without the prefix.)
        services.AddAntiforgery(options =>
        {
            options.HeaderName = AuthSchemes.AntiforgeryHeaderName;
            options.Cookie.Name = auth.AllowInsecureProviders ? "mottainai-xsrf" : AuthSchemes.AntiforgeryCookieName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = auth.AllowInsecureProviders ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.Path = "/";
        });

        var authentication = services.AddAuthentication(AuthSchemes.Cookie).AddCookie(AuthSchemes.Cookie, options =>
        {
            options.Cookie.Name = AuthSchemes.SessionCookieName;
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            // Lax, not Strict: the provider's redirect and links opened from e-mail are cross-site top-level navigations that must still carry the session.
            // State changes are POST-only and CSRF-checked, which Lax does not send cross-site anyway (docs/decisions/0005).
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.Path = "/";
            options.Cookie.IsEssential = true;
            options.ExpireTimeSpan = TimeSpan.FromDays(auth.SessionIdleDays);
            options.SlidingExpiration = true;
            options.Events = new CookieAuthenticationEvents
            {
                // The API never redirects: the SPA handles 401 and 403 itself.
                OnRedirectToLogin = context => ProblemResponses.WriteAsync(context.HttpContext, StatusCodes.Status401Unauthorized, "unauthenticated"),
                OnRedirectToAccessDenied = context => ProblemResponses.WriteAsync(context.HttpContext, StatusCodes.Status403Forbidden, "forbidden"),
            };
        });
        services.AddOptions<CookieAuthenticationOptions>(AuthSchemes.Cookie)
            .Configure<PostgresTicketStore>((options, store) => options.SessionStore = store);

        if (auth.Google.IsConfigured)
        {
            AddProvider(authentication, AuthProviders.Google, "Google", auth.Google, ["openid", "email", "profile"], auth, useManagedIdentity: false);
        }

        if (auth.Microsoft.IsConfigured)
        {
            AddProvider(authentication, AuthProviders.Microsoft, "Microsoft", auth.Microsoft, ["openid", "profile", "email"], auth, auth.Microsoft.UseManagedIdentity);
        }

        return builder;
    }

    private static void AddProvider(AuthenticationBuilder authentication, string scheme, string display, ProviderOptions provider, string[] scopes, AuthOptions auth, bool useManagedIdentity)
    {
        var callback = $"/auth/callback/{scheme}";
        authentication.AddOpenIdConnect(scheme, display, options =>
        {
            options.SignInScheme = AuthSchemes.Cookie;
            options.Authority = provider.Authority;
            options.ClientId = provider.ClientId;
            options.ClientSecret = provider.ClientSecret;
            options.CallbackPath = callback;
            options.SignedOutCallbackPath = $"/auth/signout-callback/{scheme}";
            options.RemoteSignOutPath = $"/auth/signout/{scheme}";
            options.RequireHttpsMetadata = !auth.AllowInsecureProviders;

            // Authorization code + PKCE, answered on a GET (so the Lax cookies survive the redirect). Nothing is kept: we need the identity, not access to their APIs.
            options.ResponseType = OpenIdConnectResponseType.Code;
            options.ResponseMode = OpenIdConnectResponseMode.Query;
            options.UsePkce = true;
            options.SaveTokens = false;
            options.GetClaimsFromUserInfoEndpoint = false;
            options.MapInboundClaims = false;
            options.Prompt = "select_account";
            options.Scope.Clear();
            foreach (var scope in scopes)
            {
                options.Scope.Add(scope);
            }

            options.CorrelationCookie.SameSite = SameSiteMode.Lax;
            options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
            options.NonceCookie.SameSite = SameSiteMode.Lax;
            options.NonceCookie.SecurePolicy = CookieSecurePolicy.Always;

            options.TokenValidationParameters.NameClaimType = "name";
            // The issuer comes from the provider's discovery document (its metadata), which the handler passes in as the configuration. For Microsoft's /common
            // endpoint that is a template ({tenantid}), so the check needs the token's own tid. Without a configuration there is nothing to compare: fail closed.
            options.TokenValidationParameters.IssuerValidatorUsingConfiguration = (issuer, token, _, configuration) =>
            {
                var tenant = token is JsonWebToken jwt && jwt.TryGetPayloadValue<string>("tid", out var tid) ? tid : null;
                var legacyGoogleIssuer = scheme == AuthProviders.Google && issuer == "accounts.google.com" && configuration?.Issuer == "https://accounts.google.com";

                return legacyGoogleIssuer || TenantIssuerValidator.IsValid(issuer, tenant, [configuration?.Issuer])
                    ? issuer
                    : throw new SecurityTokenInvalidIssuerException("The token issuer is not valid for this provider.") { InvalidIssuer = issuer };
            };

            options.Events = ExternalSignInEvents.Create(scheme, callback, auth, useManagedIdentity);
        });
    }

    private static void AddDataProtectionKeys(IHostApplicationBuilder builder)
    {
        var protection = builder.Services.AddDataProtection().SetApplicationName("mottainai").PersistKeysToDbContext<MottainaiDbContext>();

        // In Azure the key ring in PostgreSQL is wrapped with a Key Vault key, so a database copy alone cannot unprotect a cookie.
        var vault = builder.Configuration["KeyVault:Uri"];
        if (!string.IsNullOrWhiteSpace(vault))
        {
            protection.ProtectKeysWithAzureKeyVault(new Uri($"{vault.TrimEnd('/')}/keys/dataprotection"), new DefaultAzureCredential());
        }
    }

    private static void AddAuthorizationPolicies(IServiceCollection services)
    {
        var member = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireClaim(AuthClaims.TenantId).RequireClaim(ClaimTypes.Role).Build();

        services.AddScoped<IAuthorizationHandler, PlatformAdminHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(AuthPolicies.Authenticated, policy => policy.RequireAuthenticatedUser())
            .AddPolicy(AuthPolicies.Member, member)
            .AddPolicy(AuthPolicies.Owner, policy => policy.RequireAuthenticatedUser().RequireClaim(AuthClaims.TenantId).RequireClaim(ClaimTypes.Role, nameof(Domain.Enums.MemberRole.Owner)))
            .AddPolicy(AuthPolicies.Mcp, p => p.RequireAuthenticatedUser().RequireClaim(OAuth.McpClaims.AuthorizationId).RequireClaim(AuthClaims.TenantId).RequireClaim(ClaimTypes.Role))
            .AddPolicy(AuthPolicies.PlatformAdmin, policy => policy.RequireAuthenticatedUser().AddRequirements(new PlatformAdminRequirement()))
            // Every endpoint needs a family member unless it says otherwise.
            .SetFallbackPolicy(member);
    }
}

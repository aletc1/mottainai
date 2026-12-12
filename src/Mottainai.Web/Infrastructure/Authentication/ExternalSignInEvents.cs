using Azure.Core;
using Azure.Identity;
using DispatchR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Mottainai.Web.Application.Accounts;
using Mottainai.Web.Application.Commands.Auth;

namespace Mottainai.Web.Infrastructure.Authentication;

/// <summary>
/// What happens around the OIDC round trip. The provider's tokens are validated by the handler and then dropped here: the only thing that reaches the
/// session is our own user id (and tenant id), decided by <see cref="CompleteExternalSignIn"/>.
/// </summary>
public static class ExternalSignInEvents
{
    private const string JwtBearerAssertion = "urn:ietf:params:oauth:client-assertion-type:jwt-bearer";

    public static OpenIdConnectEvents Create(string provider, string callbackPath, AuthOptions options, bool useManagedIdentity) =>
        new()
        {
            // Behind the shared Front Door the app sees the origin host, so the redirect_uri comes from configuration, not from a forwarded host.
            OnRedirectToIdentityProvider = context =>
            {
                if (!string.IsNullOrWhiteSpace(options.PublicOrigin))
                {
                    context.ProtocolMessage.RedirectUri = options.PublicOrigin.TrimEnd('/') + callbackPath;
                }

                return Task.CompletedTask;
            },
            OnAuthorizationCodeReceived = async context =>
            {
                if (!string.IsNullOrWhiteSpace(options.PublicOrigin) && context.TokenEndpointRequest is not null)
                {
                    context.TokenEndpointRequest.RedirectUri = options.PublicOrigin.TrimEnd('/') + callbackPath;
                }

                if (useManagedIdentity && context.TokenEndpointRequest is not null)
                {
                    var token = await new DefaultAzureCredential().GetTokenAsync(new TokenRequestContext(["api://AzureADTokenExchange/.default"]), context.HttpContext.RequestAborted);
                    context.TokenEndpointRequest.ClientAssertionType = JwtBearerAssertion;
                    context.TokenEndpointRequest.ClientAssertion = token.Token;
                    context.TokenEndpointRequest.ClientSecret = null;
                }
            },
            OnTicketReceived = context => CompleteAsync(context, provider),
            OnRemoteFailure = context =>
            {
                // The provider's error text is not shown or logged: a user who cancels at the provider lands here too.
                context.HandleResponse();
                context.Response.Redirect("/login?error=provider-error");
                return Task.CompletedTask;
            },
        };

    private static async Task CompleteAsync(TicketReceivedContext context, string provider)
    {
        var services = context.HttpContext.RequestServices;
        var cancellationToken = context.HttpContext.RequestAborted;

        context.Properties!.Items.TryGetValue(SignInIntentCookie.ItemKey, out var intentItem);
        var session = await context.HttpContext.AuthenticateAsync(AuthSchemes.Cookie);
        Guid? sessionUserId = Guid.TryParse(session.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var id) ? id : null;
        var intent = SignInIntentCookie.Parse(intentItem, sessionUserId);

        var identity = context.Principal is null ? null : ExternalIdentityReader.Read(provider, context.Principal);
        var returnUrl = ReturnUrl.Sanitize(context.ReturnUri);
        if (identity is null)
        {
            Fail(context, intent, "provider-error");
            return;
        }

        var result = await services.GetRequiredService<IMediator>().Send(new CompleteExternalSignIn(identity, intent), cancellationToken);
        switch (result.Outcome)
        {
            case SignInOutcome.SignedIn:
                // A fresh session id on every sign-in; the ticket holds our ids only, not the provider's claims or the state of this round trip.
                context.Principal = SessionPrincipalFactory.Create(result.UserId!.Value, result.TenantId);
                context.Properties = new AuthenticationProperties { IsPersistent = true };
                context.ReturnUri = returnUrl;
                break;

            case SignInOutcome.Linked:
                // The existing session stays: nothing to sign in.
                context.HandleResponse();
                context.Response.Redirect(returnUrl == ReturnUrl.Default ? "/account" : returnUrl);
                break;

            default:
                Fail(context, intent, PublicError(result.Reason));
                break;
        }
    }

    private static void Fail(TicketReceivedContext context, SignInIntent intent, string error)
    {
        context.HandleResponse();
        context.Response.Redirect(intent is LinkProviderIntent ? $"/account?error={error}" : $"/login?error={error}");
    }

    /// <summary>Only a fixed set of codes reaches the browser; an unknown reason is shown as a plain failure.</summary>
    public static string PublicError(string? reason) => reason switch
    {
        "not-invited" or "no-membership" => "not-invited",
        "invitation-invalid" => "invitation-invalid",
        "invitation-email-mismatch" => "invitation-email-mismatch",
        "already-registered" => "already-registered",
        "identity-in-use" => "identity-in-use",
        "provider-already-linked" => "provider-already-linked",
        "link-session-mismatch" => "link-session-mismatch",
        _ => "provider-error",
    };
}

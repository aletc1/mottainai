using Microsoft.AspNetCore.DataProtection;
using Mottainai.Web.Application.Accounts;

namespace Mottainai.Web.Infrastructure.Authentication;

/// <summary>
/// Carries "accept this invitation" or "link a provider for this user" from a CSRF-checked POST to the login navigation, so a secret never travels in a URL.
/// The value is Data-Protected and time-limited (15 minutes), HttpOnly and consumed (deleted) by the login that reads it.
/// </summary>
public sealed class SignInIntentCookie(IDataProtectionProvider protection)
{
    public const string ItemKey = "mottainai.intent";

    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    private readonly ITimeLimitedDataProtector _protector = protection.CreateProtector("Mottainai.SignInIntent").ToTimeLimitedDataProtector();

    public void WriteInvitation(HttpContext context, string token) => Write(context, "invite|" + token);

    public void WriteLink(HttpContext context, Guid userId) => Write(context, "link|" + userId.ToString("D"));

    /// <summary>The intent as the string kept in the OIDC state, and the cookie removed. Null when there is none or it is expired or tampered with.</summary>
    public string? Consume(HttpContext context)
    {
        var value = context.Request.Cookies[AuthSchemes.IntentCookieName];
        if (value is null)
        {
            return null;
        }

        context.Response.Cookies.Delete(AuthSchemes.IntentCookieName, Options());
        try
        {
            return _protector.Unprotect(value);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    public static SignInIntent Parse(string? item, Guid? sessionUserId)
    {
        if (item is not null)
        {
            var separator = item.IndexOf('|', StringComparison.Ordinal);
            if (separator > 0)
            {
                var kind = item[..separator];
                var value = item[(separator + 1)..];
                if (kind == "invite")
                {
                    return new AcceptInvitationIntent(value);
                }

                if (kind == "link" && Guid.TryParse(value, out var userId))
                {
                    return new LinkProviderIntent(userId, sessionUserId);
                }
            }
        }

        return new LoginIntent();
    }

    private void Write(HttpContext context, string value) =>
        context.Response.Cookies.Append(AuthSchemes.IntentCookieName, _protector.Protect(value, Lifetime), Options());

    private static CookieOptions Options() => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Lax,
        Path = "/",
        IsEssential = true,
    };
}

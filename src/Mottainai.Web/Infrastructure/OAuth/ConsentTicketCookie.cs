using Microsoft.Extensions.Options;
using Mottainai.Web.Infrastructure.Authentication;

namespace Mottainai.Web.Infrastructure.OAuth;

/// <summary>
/// The cookie that carries the consent ticket from the consent API to <c>/oauth/authorize</c>. <c>Lax</c> so it rides the top-level navigation back to the
/// authorisation endpoint; HttpOnly, 5 minutes. In the local plain-http mode it has no <c>__Host-</c> prefix (the browser refuses one without Secure), like
/// the antiforgery cookie.
/// </summary>
public sealed class ConsentTicketCookie(IOptions<AuthOptions> auth)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    public string Name => auth.Value.AllowInsecureProviders ? "mottainai-consent" : "__Host-mottainai-consent";

    public void Append(HttpResponse response, string value) =>
        response.Cookies.Append(Name, value, Options(Lifetime));

    public void Delete(HttpResponse response) => response.Cookies.Delete(Name, Options(null));

    public string? Read(HttpRequest request) => request.Cookies.TryGetValue(Name, out var value) && !string.IsNullOrEmpty(value) ? value : null;

    private CookieOptions Options(TimeSpan? maxAge) => new()
    {
        HttpOnly = true,
        Secure = !auth.Value.AllowInsecureProviders,
        SameSite = SameSiteMode.Lax,
        Path = "/",
        MaxAge = maxAge,
        IsEssential = true,
    };
}

namespace Mottainai.Web.Infrastructure.Authentication;

public static class AuthSchemes
{
    public const string Cookie = "Cookies";

    public const string SessionCookieName = "__Host-mottainai";

    public const string IntentCookieName = "__Host-mottainai-intent";

    public const string AntiforgeryCookieName = "__Host-mottainai-xsrf";

    public const string AntiforgeryHeaderName = "X-XSRF-TOKEN";

    /// <summary>Required on every state-changing request: a custom header cannot be sent cross-site without a CORS preflight, which there is no policy to approve.</summary>
    public const string RequestHeaderName = "X-Mottainai-Request";
}

namespace Mottainai.Web.Infrastructure.Authentication;

/// <summary>Only a path of this site may be returned to after sign-in; anything else becomes "/". This stops open redirects.</summary>
public static class ReturnUrl
{
    public const string Default = "/";

    public static string Sanitize(string? returnUrl)
    {
        if (string.IsNullOrEmpty(returnUrl) || returnUrl.Length > 2048)
        {
            return Default;
        }

        // Must be a path ("/x"), not a scheme-relative ("//host"), a backslash variant ("/\host") or a control character that a browser may drop.
        if (returnUrl[0] != '/' || returnUrl.StartsWith("//", StringComparison.Ordinal) || returnUrl.StartsWith("/\\", StringComparison.Ordinal))
        {
            return Default;
        }

        if (returnUrl.Any(c => char.IsControl(c) || c == '\\'))
        {
            return Default;
        }

        return Uri.TryCreate(returnUrl, UriKind.Relative, out _) ? returnUrl : Default;
    }
}

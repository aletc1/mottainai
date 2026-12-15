namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// The addresses the register's index hands out (the xBRL-JSON and the report itself) are the register's own, but they come from outside, go into a request path and are shown to a person as a link:
/// only a plain path on the register's own host is accepted (a leading slash, segments of letters, digits, dots, dashes and underscores, never a segment made of dots only). Anything else is dropped
/// where the index is read, so it is never stored and never put after the host (<c>@other.example</c> would turn the host into a user name).
/// </summary>
public static class EsefUrls
{
    public const int MaxLength = 300;

    public static bool IsRegisterPath(string? path)
    {
        if (path is not { Length: > 1 and <= MaxLength } || path[0] != '/' || path[1] == '/')
        {
            return false;
        }

        var segments = path[1..].Split('/');
        if (segments.Length > 10)
        {
            return false;
        }

        return segments.All(s => s.Length is > 0 and <= 120 && !s.All(c => c == '.') && s.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_'));
    }

    /// <summary>The path when it is one, else null.</summary>
    public static string? OrNull(string? path) => IsRegisterPath(path) ? path : null;
}

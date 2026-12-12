using System.Globalization;
using System.Text;

namespace Mottainai.Web.Application.Classification;

/// <summary>Rules compare text ignoring case and accents: the movement's text and the rule's plain text go through this (a regex pattern only loses its accents: <see cref="StripAccents"/>).</summary>
public static class TextNormalizer
{
    /// <summary>
    /// A regular expression pattern without its accents but with its case as written: <c>\D</c> and <c>\P{L}</c> mean the opposite of <c>\d</c> and <c>\p{L}</c>, so a pattern is never lower-cased
    /// (the matching ignores case anyway).
    /// </summary>
    public static string StripAccents(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }

        var decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.ToLowerInvariant(c));
            }
        }

        return builder.ToString();
    }
}

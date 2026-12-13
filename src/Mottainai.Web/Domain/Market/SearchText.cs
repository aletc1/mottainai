using System.Globalization;
using System.Text;

namespace Mottainai.Web.Domain.Market;

/// <summary>The form in which names, tickers and ISINs are searched: lower case, no accents, single spaces. The stored <c>search_text</c> and the query go through the same function.</summary>
public static class SearchText
{
    public static string Normalise(params string?[] parts)
    {
        var decomposed = string.Join(' ', parts.Where(p => !string.IsNullOrWhiteSpace(p))).ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var previousSpace = true;
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            var space = char.IsWhiteSpace(c);
            if (space && previousSpace)
            {
                continue;
            }

            builder.Append(space ? ' ' : c);
            previousSpace = space;
        }

        return builder.ToString().TrimEnd();
    }
}

using System.Text.RegularExpressions;
using Mottainai.Web.Application.Banking;

namespace Mottainai.Web.Infrastructure.EnableBanking.Mapping;

internal static partial class MappingText
{
    /// <summary>Collapses every run of whitespace (no-break spaces and line breaks included) to one space, trims, and masks any IBAN in the text. Empty becomes null.</summary>
    public static string? Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var collapsed = Whitespace().Replace(text, " ").Trim();

        return collapsed.Length == 0 ? null : RawPayloadSanitizer.MaskIbansInText(collapsed);
    }

    /// <summary>A technical value (reference, code) kept as the bank sent it, except that blank means absent.</summary>
    public static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}

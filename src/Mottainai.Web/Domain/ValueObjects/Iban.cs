using System.Text.RegularExpressions;

namespace Mottainai.Web.Domain.ValueObjects;

/// <summary>Normalisation and detection of IBANs. A full IBAN is never stored or logged; see <see cref="MaskedIban"/> and <see cref="IbanHash"/>.</summary>
public static partial class Iban
{
    /// <summary>Keeps letters and digits only and upper-cases, so the same IBAN always hashes the same way whatever separators it came with.</summary>
    public static string Normalise(string iban)
    {
        ArgumentNullException.ThrowIfNull(iban);
        return new string(iban.Where(char.IsAsciiLetterOrDigit).ToArray()).ToUpperInvariant();
    }

    public static bool IsWellFormed(string normalised) => WellFormedPattern().IsMatch(normalised);

    /// <summary>
    /// Finds IBAN-shaped text inside free text: any letter case, optional space, hyphen, dot or no-break space between groups, no
    /// word boundaries (an IBAN glued to letters or digits before or after is still found). It over-matches on purpose (it may take the text that follows): masking too much is harmless,
    /// missing one would store a full IBAN.
    /// </summary>
    public static MatchCollection FindInText(string text) => EmbeddedPattern().Matches(text);

    [GeneratedRegex("^[A-Z]{2}[0-9]{2}[A-Z0-9]{8,30}$")]
    private static partial Regex WellFormedPattern();

    [GeneratedRegex(@"[A-Za-z]{2}[0-9]{2}(?:[ .\-\u00A0]?[A-Za-z0-9]{4}){2,7}(?:[ .\-\u00A0]?[A-Za-z0-9]{1,3})?")]
    private static partial Regex EmbeddedPattern();
}

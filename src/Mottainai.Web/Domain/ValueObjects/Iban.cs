using System.Text.RegularExpressions;

namespace Mottainai.Web.Domain.ValueObjects;

/// <summary>Normalisation and detection of IBANs. A full IBAN is never stored or logged; see <see cref="MaskedIban"/> and <see cref="IbanHash"/>.</summary>
public static partial class Iban
{
    /// <summary>Removes spaces and upper-cases, so the same IBAN always hashes the same way.</summary>
    public static string Normalise(string iban)
    {
        ArgumentNullException.ThrowIfNull(iban);
        return new string(iban.Where(c => !char.IsWhiteSpace(c)).ToArray()).ToUpperInvariant();
    }

    public static bool IsWellFormed(string normalised) => WellFormedPattern().IsMatch(normalised);

    /// <summary>Finds IBAN-shaped text inside free text (with or without spaces). It over-matches on purpose: masking too much is harmless.</summary>
    public static MatchCollection FindInText(string text) => EmbeddedPattern().Matches(text);

    [GeneratedRegex("^[A-Z]{2}[0-9]{2}[A-Z0-9]{8,30}$")]
    private static partial Regex WellFormedPattern();

    [GeneratedRegex(@"\b[A-Z]{2}[0-9]{2} ?(?:[A-Z0-9]{4} ?){2,7}[A-Z0-9]{1,4}\b")]
    private static partial Regex EmbeddedPattern();
}

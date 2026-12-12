using System.Text.RegularExpressions;

namespace Mottainai.Web.Domain.ValueObjects;

/// <summary>
/// The only form of an IBAN that is stored for display: the first four and last four characters, e.g.
/// <c>ES12 **** **** **** 1234</c>. The middle is always three groups, so the length of the IBAN is not revealed either.
/// </summary>
public readonly partial record struct MaskedIban
{
    private MaskedIban(string value) => Value = value;

    public string Value { get; }

    public static MaskedIban From(string iban)
    {
        var normalised = Iban.Normalise(iban);
        if (!Iban.IsWellFormed(normalised))
        {
            throw new ArgumentException("Not an IBAN.", nameof(iban));
        }

        return new MaskedIban($"{normalised[..4]} **** **** **** {normalised[^4..]}");
    }

    /// <summary>Reads a value previously produced by <see cref="From"/> (for example from the database).</summary>
    public static MaskedIban Parse(string stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        if (!StoredPattern().IsMatch(stored))
        {
            throw new ArgumentException("Not a masked IBAN.", nameof(stored));
        }

        return new MaskedIban(stored);
    }

    public override string ToString() => Value;

    [GeneratedRegex(@"^[A-Z]{2}[0-9]{2} \*{4} \*{4} \*{4} [A-Z0-9]{4}$")]
    private static partial Regex StoredPattern();
}

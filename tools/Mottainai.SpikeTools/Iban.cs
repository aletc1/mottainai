using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;

namespace Mottainai.SpikeTools;

public static partial class Iban
{
    /// <summary>Every fake IBAN has a body starting with this marker; the fixture scanner accepts only those.</summary>
    public const string FakeMarker = "9999";

    [GeneratedRegex(@"\b[A-Z]{2}\d{2}[A-Z0-9]{11,30}\b")]
    public static partial Regex Pattern();

    public static bool IsValid(string iban)
    {
        if (iban.Length is < 15 or > 34)
        {
            return false;
        }

        var rearranged = iban[4..] + iban[..4];
        var digits = new StringBuilder();
        foreach (var c in rearranged)
        {
            if (char.IsAsciiDigit(c))
            {
                digits.Append(c);
            }
            else if (char.IsAsciiLetterUpper(c))
            {
                digits.Append(c - 'A' + 10);
            }
            else
            {
                return false;
            }
        }

        return BigInteger.Parse(digits.ToString(), System.Globalization.CultureInfo.InvariantCulture) % 97 == 1;
    }

    /// <summary>Valid by checksum, or shaped like a Spanish IBAN (a mistyped one is still personal data).</summary>
    public static bool LooksLikeIban(string candidate) =>
        IsValid(candidate) || (candidate.Length == 24 && candidate.StartsWith("ES", StringComparison.Ordinal) && candidate[2..].All(char.IsAsciiDigit));

    public static bool IsFake(string iban) => iban.Length > 8 && iban.AsSpan(4).StartsWith(FakeMarker, StringComparison.Ordinal);

    /// <summary>A valid IBAN of the same country and length whose body starts with <see cref="FakeMarker"/>.</summary>
    public static string MakeFake(string countryCode, int length, long sequence)
    {
        var bodyLength = length - 4;
        var body = FakeMarker + sequence.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(bodyLength - FakeMarker.Length, '0');
        body = body[^bodyLength..];

        var checkInput = body + countryCode + "00";
        var digits = new StringBuilder();
        foreach (var c in checkInput)
        {
            digits.Append(char.IsAsciiDigit(c) ? c.ToString() : (c - 'A' + 10).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        var check = 98 - (int)(BigInteger.Parse(digits.ToString(), System.Globalization.CultureInfo.InvariantCulture) % 97);

        return $"{countryCode}{check:00}{body}";
    }
}

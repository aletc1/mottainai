namespace Mottainai.Web.Application.Market;

/// <summary>The check of an ISIN: two letters, nine letters or digits and a check digit (ISO 6166, the Luhn algorithm over the letters turned into numbers). A typo is refused before any source is asked.</summary>
public static class Isin
{
    public const string SourceName = "isin-lookup";

    public static bool IsValid(string? value)
    {
        if (value is not { Length: 12 } || !char.IsAsciiLetterUpper(value[0]) || !char.IsAsciiLetterUpper(value[1]) || !char.IsAsciiDigit(value[11]))
        {
            return false;
        }

        var digits = new List<int>(24);
        foreach (var c in value)
        {
            if (char.IsAsciiDigit(c))
            {
                digits.Add(c - '0');
            }
            else if (char.IsAsciiLetterUpper(c))
            {
                var n = c - 'A' + 10;
                digits.Add(n / 10);
                digits.Add(n % 10);
            }
            else
            {
                return false;
            }
        }

        var sum = 0;
        var doubleIt = false;
        for (var i = digits.Count - 1; i >= 0; i--)
        {
            var d = digits[i];
            if (doubleIt)
            {
                d *= 2;
                d = d > 9 ? d - 9 : d;
            }

            sum += d;
            doubleIt = !doubleIt;
        }

        return sum % 10 == 0;
    }
}

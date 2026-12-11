using System.Text.RegularExpressions;

namespace Mottainai.SpikeTools;

/// <summary>
/// Last line of defence before fixtures are committed: it rejects anything that looks like real personal or bank data.
/// Fakes made by the anonymiser are recognisable (IBAN body starting 9999, DNI starting 0000, emails at example.invalid)
/// and pass. <c>forbidden</c> holds values known to be real (taken from the raw dumps) that must not appear at all.
/// </summary>
public static partial class FixtureScanner
{
    public static IReadOnlyList<ScanFinding> Scan(string directory, IReadOnlyCollection<string> forbidden)
    {
        var findings = new List<ScanFinding>();
        var normalisedForbidden = forbidden.Where(v => v.Length >= 3).Select(TextNormaliser.Normalise).Distinct(StringComparer.Ordinal).ToList();

        foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var text = File.ReadAllText(file);
            var relative = Path.GetRelativePath(directory, file);

            Add(findings, relative, "iban-not-fake", IbanPattern().Matches(text).Count(m => IsRealIban(m.Value)));
            Add(findings, relative, "card-number", CardPattern().Matches(text).Count(m => IsCardNumber(m.Value)));
            Add(findings, relative, "spanish-phone", PhonePattern().Count(text));
            Add(findings, relative, "dni-nie", DniPattern().Matches(text).Count(m => !IsFakeDni(m.Value)));
            Add(findings, relative, "email", EmailPattern().Matches(text).Count(m => !m.Value.EndsWith("@example.invalid", StringComparison.Ordinal)));

            var normalisedText = TextNormaliser.Normalise(text);
            Add(findings, relative, "known-real-value", normalisedForbidden.Count(v => normalisedText.Contains(v, StringComparison.Ordinal)));
        }

        return findings;
    }

    private static void Add(List<ScanFinding> findings, string file, string rule, int count)
    {
        if (count > 0)
        {
            findings.Add(new ScanFinding(file, rule, count));
        }
    }

    private static bool IsRealIban(string candidate) =>
        !Iban.IsFake(candidate) && Iban.LooksLikeIban(candidate);

    private static bool IsCardNumber(string candidate)
    {
        var digits = new string(candidate.Where(char.IsAsciiDigit).ToArray());

        return digits.Length is >= 13 and <= 19 && Luhn.IsValid(digits);
    }

    private static bool IsFakeDni(string candidate) => candidate.StartsWith("0000", StringComparison.Ordinal) || candidate.StartsWith("X0000", StringComparison.Ordinal);

    [GeneratedRegex(@"\b[A-Z]{2}\d{2}[A-Z0-9]{11,30}\b")]
    private static partial Regex IbanPattern();

    [GeneratedRegex(@"(?<!\d)(?:\d[ -]?){13,19}(?!\d)")]
    private static partial Regex CardPattern();

    [GeneratedRegex(@"(?<![\d+])(?:(?:\+|00)34[ ]?)?[6-9]\d{2}[ -]?\d{3}[ -]?\d{3}(?!\d)")]
    private static partial Regex PhonePattern();

    [GeneratedRegex(@"(?<![A-Za-z0-9])(?:\d{8}|[XYZ]\d{7})[A-Z](?![A-Za-z0-9])")]
    private static partial Regex DniPattern();

    [GeneratedRegex(@"[\w.+-]+@[\w-]+\.[\w.-]+")]
    private static partial Regex EmailPattern();
}

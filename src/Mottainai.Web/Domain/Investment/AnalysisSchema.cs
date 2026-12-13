using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Mottainai.Web.Domain.Investment;

/// <summary>
/// The fixed shape of a saved analysis, schema version 1. Five text sections with a length each; nothing else is accepted, and in particular nothing that reads as a verdict
/// (no buy or sell, target price or portfolio split): the app describes, the person decides (docs/decisions/0018). Pure: no I/O, so the rules are unit-tested alone.
/// INV-9 will add the "tarjeta 8" questions and annual-report risks as schema version 2.
/// </summary>
public static partial class AnalysisSchema
{
    public const int CurrentVersion = 1;

    /// <summary>The most versions kept per asset and family; saving one more removes the oldest.</summary>
    public const int MaxVersionsPerAsset = 20;

    /// <summary>UTF-8 bytes of all the sections together.</summary>
    public const int MaxTotalBytes = 16 * 1024;

    public sealed record Section(string Name, bool Required, int MaxLength);

    public static readonly IReadOnlyList<Section> Sections =
    [
        new("summary", true, 800),
        new("performanceAndRisk", true, 1_500),
        new("income", false, 600),
        new("whatToWatch", true, 1_200),
        new("openQuestions", false, 800),
    ];

    /// <summary>A field name containing one of these reads as advice about what to do with money. Only unknown fields are checked, so a known section never trips it.</summary>
    private static readonly string[] VerdictWords = ["recommend", "verdict", "buy", "sell", "hold", "target", "allocation", "portfolio", "rating", "advice", "action", "signal", "score"];

    public static bool IsValidLanguage(string? language) => language is { Length: >= 2 and <= 12 } && LanguagePattern().IsMatch(language);

    public static AnalysisValidation Validate(JsonElement sections)
    {
        if (sections.ValueKind != JsonValueKind.Object)
        {
            return AnalysisValidation.Fail("analysis-invalid-sections");
        }

        var given = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in sections.EnumerateObject())
        {
            var section = Sections.FirstOrDefault(s => string.Equals(s.Name, property.Name, StringComparison.Ordinal));
            if (section is null)
            {
                return AnalysisValidation.Fail(LooksLikeVerdict(property.Name) ? "analysis-verdict-field" : "analysis-unknown-field", SafeName(property.Name));
            }

            if (property.Value.ValueKind == JsonValueKind.Null)
            {
                continue;
            }

            if (property.Value.ValueKind != JsonValueKind.String)
            {
                return AnalysisValidation.Fail("analysis-section-invalid", section.Name);
            }

            if (given.ContainsKey(section.Name))
            {
                return AnalysisValidation.Fail("analysis-section-invalid", section.Name);
            }

            // A NUL cannot be stored in PostgreSQL text and means nothing in prose.
            if (!TryReadText(property.Value, out var raw))
            {
                return AnalysisValidation.Fail("analysis-section-invalid", section.Name);
            }

            var text = raw.Replace("\0", string.Empty, StringComparison.Ordinal).Trim();
            if (text.Length > section.MaxLength)
            {
                return AnalysisValidation.Fail("analysis-section-too-long", section.Name);
            }

            if (text.Length > 0)
            {
                given[section.Name] = text;
            }
        }

        foreach (var section in Sections.Where(s => s.Required && !given.ContainsKey(s.Name)))
        {
            return AnalysisValidation.Fail("analysis-section-missing", section.Name);
        }

        if (given.Values.Sum(v => Encoding.UTF8.GetByteCount(v)) > MaxTotalBytes)
        {
            return AnalysisValidation.Fail("analysis-too-large");
        }

        // Keep the declared order, so the stored document and the page always read the same way.
        return AnalysisValidation.Ok(Sections.Where(s => given.ContainsKey(s.Name)).ToDictionary(s => s.Name, s => given[s.Name], StringComparer.Ordinal));
    }

    /// <summary>The text of a section, or false when it is not valid Unicode: a lone surrogate (<c>\ud800</c>) passes the JSON parser's escapes but PostgreSQL's jsonb refuses it.</summary>
    private static bool TryReadText(JsonElement value, out string text)
    {
        text = string.Empty;
        try
        {
            text = value.GetString() ?? string.Empty;
        }
        catch (InvalidOperationException)
        {
            return false;
        }

        for (var i = 0; i < text.Length; i++)
        {
            if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
            {
                i++;
            }
            else if (char.IsSurrogate(text[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool LooksLikeVerdict(string name)
    {
        var plain = new string(name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        return VerdictWords.Any(plain.Contains);
    }

    /// <summary>The field name as the model wrote it, reduced to what is safe to echo back: it is the client's own text.</summary>
    private static string SafeName(string name)
    {
        var clean = new string(name.Where(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.').Take(40).ToArray());
        return clean.Length == 0 ? "?" : clean;
    }

    [GeneratedRegex("^[a-z]{2,3}(-[A-Za-z0-9]{2,8})?$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex LanguagePattern();
}

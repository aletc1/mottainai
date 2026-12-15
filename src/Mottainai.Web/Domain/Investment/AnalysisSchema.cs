using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Mottainai.Web.Domain.Investment;

/// <summary>
/// The fixed shape of a saved analysis. Version 1 has five text sections with a length each; version 2 (INV-7b) adds the five questions of the long-term checklist that only reading
/// can answer (how it makes money, lasting advantages, room to grow, how capital is used, risks), each with an optional mark. Version 2 is a superset: everything valid in version 1 is
/// valid in version 2, and rows saved as version 1 keep reading as they are. Every section is a plain string, a mark included. Nothing else is accepted, and in particular nothing that reads
/// as a verdict (no buy or sell, target price or portfolio split): the app describes, the person decides (docs/decisions/0018). Pure: no I/O, so the rules are unit-tested alone.
/// INV-9 keeps the weekly comment, the comparison and the "out of date" rules.
/// </summary>
public static partial class AnalysisSchema
{
    public const int CurrentVersion = 2;

    /// <summary>The most versions kept per asset and family; saving one more removes the oldest.</summary>
    public const int MaxVersionsPerAsset = 20;

    /// <summary>UTF-8 bytes of all the sections together.</summary>
    public const int MaxTotalBytes = 16 * 1024;

    /// <summary>What a mark may say about a question: the sources show signs of it, show a concern, or do not settle it. It describes what was read for that question, never the asset.</summary>
    public static readonly IReadOnlyList<string> Marks = ["evidence", "concern", "unclear"];

    /// <summary>A section. <c>MarkOf</c> names the text section this one is the mark of: its value must be one of <see cref="Marks"/> and it is only accepted together with that text.</summary>
    public sealed record Section(string Name, bool Required, int MaxLength, string? MarkOf = null);

    public static readonly IReadOnlyList<Section> Sections =
    [
        new("summary", true, 800),
        new("performanceAndRisk", true, 1_500),
        new("income", false, 600),
        new("whatToWatch", true, 1_200),
        new("openQuestions", false, 800),
        // Version 2 (INV-7b): the questions of the long-term checklist that only reading can answer.
        new("businessModel", false, 800),
        new("businessModelMark", false, 40, "businessModel"),
        new("moat", false, 800),
        new("moatMark", false, 40, "moat"),
        new("growthRunway", false, 800),
        new("growthRunwayMark", false, 40, "growthRunway"),
        new("capitalAllocation", false, 800),
        new("capitalAllocationMark", false, 40, "capitalAllocation"),
        new("risks", false, 1_200),
        new("risksMark", false, 40, "risks"),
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

            // A mark is one of three words, written in any case.
            if (section.MarkOf is not null)
            {
                text = text.ToLowerInvariant();
                if (!Marks.Contains(text))
                {
                    return AnalysisValidation.Fail("analysis-mark-invalid", section.Name);
                }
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

        // A mark says what was read for a question: it has no place without the text that says it.
        foreach (var section in Sections.Where(s => s.MarkOf is not null && given.ContainsKey(s.Name) && !given.ContainsKey(s.MarkOf)))
        {
            return AnalysisValidation.Fail("analysis-mark-without-text", section.Name);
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

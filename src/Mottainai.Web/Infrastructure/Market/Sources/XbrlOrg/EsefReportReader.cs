using System.Globalization;
using System.Text.Json;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;

namespace Mottainai.Web.Infrastructure.Market.Sources.XbrlOrg;

/// <summary>
/// Reads an ESEF report in xBRL-JSON with a forward-only reader over the bytes: no document tree is built, a fact of a concept nobody asked for is skipped where it stands, and the HTML of a note is
/// decoded only for the notes the application stores. A fact counts only when it has no dimension beyond concept, entity, period, unit and language (a dimensional fact is a part, not the total).
/// The period follows the xBRL-JSON convention: an end is the day after the last day, for a duration and for an instant. A report states each of its two years once, and the same figure with two
/// different values is kept as two facts of the same filing (the builder takes the later period's).
/// </summary>
public static class EsefReportReader
{
    public static EsefReportRead Read(ReadOnlySpan<byte> json, ConceptMap map, EsefReportRef report, bool withNotes)
    {
        var byConcept = new Dictionary<string, List<OfficialFact>>(StringComparer.Ordinal);
        var notes = new Dictionary<string, EsefTextBlock>(StringComparer.Ordinal);
        string? language = null;
        var facts = 0;
        var reader = new Utf8JsonReader(json);
        try
        {
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            {
                throw new JsonException();
            }

            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                if (!reader.ValueTextEquals("facts"u8))
                {
                    reader.Read();
                    reader.Skip();
                    continue;
                }

                reader.Read();
                while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
                {
                    reader.Read();
                    facts++;
                    ReadFact(ref reader, map, report, withNotes, byConcept, notes, ref language);
                }
            }
        }
        catch (JsonException)
        {
            throw new MarketSourceException(MarketSources.XbrlOrg, "schema-changed");
        }

        return new EsefReportRead(
            new CompanyFacts(byConcept.ToDictionary(c => c.Key, c => (IReadOnlyList<OfficialFact>)c.Value, StringComparer.Ordinal), false, true),
            [.. notes.Values.OrderBy(n => n.Key, StringComparer.Ordinal)],
            language,
            facts);
    }

    private static void ReadFact(ref Utf8JsonReader reader, ConceptMap map, EsefReportRef report, bool withNotes, Dictionary<string, List<OfficialFact>> byConcept, Dictionary<string, EsefTextBlock> notes, ref string? language)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            reader.Skip();

            return;
        }

        // The value may come before the dimensions that say what it is: remember where it is (a copy of the reader, which is a view over the same bytes) and skip it.
        var valueAt = default(Utf8JsonReader);
        var hasValue = false;
        string? concept = null, period = null, unit = null, factLanguage = null;
        var dimensional = false;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            if (reader.ValueTextEquals("value"u8))
            {
                reader.Read();
                valueAt = reader;
                hasValue = true;
                reader.Skip();
            }
            else if (reader.ValueTextEquals("dimensions"u8))
            {
                reader.Read();
                if (reader.TokenType != JsonTokenType.StartObject)
                {
                    reader.Skip();
                    continue;
                }

                while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
                {
                    var name = reader.GetString();
                    reader.Read();
                    switch (name)
                    {
                        case "concept":
                            concept = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
                            break;
                        case "period":
                            period = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
                            break;
                        case "unit":
                            unit = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
                            break;
                        case "language":
                            factLanguage = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
                            break;
                        case "entity":
                            break;
                        default:
                            dimensional = true;
                            reader.Skip();
                            break;
                    }
                }
            }
            else
            {
                reader.Read();
                reader.Skip();
            }
        }

        if (dimensional || !hasValue || concept is null || period is null)
        {
            return;
        }

        if (map.ConceptSet.Contains(concept) && unit is not null && Period(period) is { } span && Number(valueAt) is { } number)
        {
            if (!byConcept.TryGetValue(concept, out var list))
            {
                byConcept[concept] = list = [];
            }

            list.Add(new OfficialFact(span.Start, span.End, number, Unit(unit), report.Accession, OfficialYearsBuilder.EsefForm, report.Filed, report.DateBasis));

            return;
        }

        if (withNotes && EsefNotes.ByConcept.TryGetValue(concept, out var note) && valueAt.TokenType == JsonTokenType.String && Period(period) is { } noteSpan
            && valueAt.ValueSpan.Length <= EsefNotes.MaxHtmlChars && (!notes.TryGetValue(note.Key, out var kept) || kept.PeriodEnd < noteSpan.End) && valueAt.GetString() is { Length: > 0 } html)
        {
            notes[note.Key] = new EsefTextBlock(note.Key, html, noteSpan.End);
            language ??= factLanguage is { Length: > 0 and <= 5 } ? factLanguage : null;
        }
    }

    private static decimal? Number(Utf8JsonReader value) => value.TokenType switch
    {
        JsonTokenType.Number => value.TryGetDecimal(out var number) ? number : null,
        JsonTokenType.String => decimal.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : null,
        _ => null,
    };

    /// <summary>An instant has one date, a duration two; the end is the day after the last day (at midnight), so one day is taken off it.</summary>
    private static (DateOnly? Start, DateOnly End)? Period(string period)
    {
        var parts = period.Split('/');
        if (parts.Length is < 1 or > 2 || !DateTime.TryParse(parts[^1], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var end))
        {
            return null;
        }

        var last = end.TimeOfDay == TimeSpan.Zero ? DateOnly.FromDateTime(end).AddDays(-1) : DateOnly.FromDateTime(end);
        if (parts.Length == 1)
        {
            return (null, last);
        }

        return DateTime.TryParse(parts[0], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var start) ? (DateOnly.FromDateTime(start), last) : null;
    }

    /// <summary><c>iso4217:EUR</c> to <c>EUR</c>, <c>iso4217:EUR/xbrli:shares</c> to <c>EUR/shares</c>, <c>xbrli:shares</c> to <c>shares</c>.</summary>
    internal static string Unit(string unit) => string.Join('/', unit.Split('/').Select(part => part[(part.IndexOf(':', StringComparison.Ordinal) + 1)..]));
}

using System.Globalization;
using System.Text.Json;
using Mottainai.Web.Application.Market.Official;

namespace Mottainai.Web.Infrastructure.Market.Sources.Sec;

/// <summary>
/// Reads a company's <c>companyfacts</c> document with a forward-only reader, keeping only the facts of the concepts the map names and skipping the rest without building anything (the largest
/// document is 30 MiB and holds thousands of concepts the application never reads). Facts with no usable value or date are dropped.
/// </summary>
public static class SecCompanyFactsReader
{
    public static CompanyFacts Read(ReadOnlySpan<byte> json, ConceptMap map)
    {
        var byConcept = new Dictionary<string, List<OfficialFact>>(StringComparer.Ordinal);
        var (usGaap, ifrs) = (false, false);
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
                    var taxonomy = reader.GetString()!;
                    (usGaap, ifrs) = (usGaap || taxonomy == "us-gaap", ifrs || taxonomy == "ifrs-full");
                    reader.Read();
                    ReadTaxonomy(ref reader, taxonomy, map, byConcept);
                }
            }
        }
        catch (JsonException)
        {
            throw new Application.Market.MarketSourceException(MarketSources.Sec, "schema-changed");
        }

        return new CompanyFacts(byConcept.ToDictionary(c => c.Key, c => (IReadOnlyList<OfficialFact>)c.Value, StringComparer.Ordinal), usGaap, ifrs);
    }

    private static void ReadTaxonomy(ref Utf8JsonReader reader, string taxonomy, ConceptMap map, Dictionary<string, List<OfficialFact>> byConcept)
    {
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var concept = $"{taxonomy}:{reader.GetString()}";
            reader.Read();
            if (!map.ConceptSet.Contains(concept))
            {
                reader.Skip();
                continue;
            }

            var facts = new List<OfficialFact>();
            ReadConcept(ref reader, facts);
            if (facts.Count > 0)
            {
                byConcept[concept] = facts;
            }
        }
    }

    private static void ReadConcept(ref Utf8JsonReader reader, List<OfficialFact> facts)
    {
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            if (!reader.ValueTextEquals("units"u8))
            {
                reader.Read();
                reader.Skip();
                continue;
            }

            reader.Read();
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                var unit = reader.GetString()!;
                reader.Read();
                while (reader.Read() && reader.TokenType == JsonTokenType.StartObject)
                {
                    if (ReadFact(ref reader, unit) is { } fact)
                    {
                        facts.Add(fact);
                    }
                }
            }
        }
    }

    private static OfficialFact? ReadFact(ref Utf8JsonReader reader, string unit)
    {
        DateOnly? start = null, end = null, filed = null;
        decimal? value = null;
        string? accession = null, form = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var name = reader.GetString();
            reader.Read();
            switch (name)
            {
                case "start":
                    start = Date(ref reader);
                    break;
                case "end":
                    end = Date(ref reader);
                    break;
                case "filed":
                    filed = Date(ref reader);
                    break;
                case "val":
                    value = reader.TokenType == JsonTokenType.Number && reader.TryGetDecimal(out var v) ? v : null;
                    break;
                case "accn":
                    accession = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
                    break;
                case "form":
                    form = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
                    break;
                default:
                    reader.Skip();
                    break;
            }
        }

        return end is { } e && filed is { } f && value is { } val && accession is not null && form is not null ? new OfficialFact(start, e, val, unit, accession, form, f) : null;
    }

    private static DateOnly? Date(ref Utf8JsonReader reader) =>
        reader.TokenType == JsonTokenType.String && DateOnly.TryParseExact(reader.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
}

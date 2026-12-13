using System.Globalization;
using System.Text.Json;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// Reads an xBRL-JSON report (the format filings.xbrl.org serves). Facts with any dimension other than concept, entity, period and unit are not the statement's own totals and are
/// skipped. Periods are ISO intervals whose end is exclusive (a year to 31 December ends "01-01 of the next year") and an instant is written as the day after.
/// </summary>
internal static class XbrlJsonReader
{
    private static readonly HashSet<string> StandardPrefixes = new(StringComparer.Ordinal) { "ifrs-full", "esef_cor", "ifrs", "xbrli", "dei", "us-gaap", "link", "xbrldi", "iso4217", "utr" };
    private static readonly HashSet<string> CoreDimensions = new(StringComparer.Ordinal) { "concept", "entity", "period", "unit", "language" };

    public static EsefReport Read(JsonElement root)
    {
        var report = new EsefReport();
        if (!root.TryGetProperty("facts", out var facts))
        {
            return report;
        }

        var currencies = new Dictionary<string, int>(StringComparer.Ordinal);
        var grouped = new Dictionary<(string Concept, string Unit), List<FactEntry>>();
        foreach (var fact in facts.EnumerateObject())
        {
            if (!fact.Value.TryGetProperty("dimensions", out var dimensions) || !fact.Value.TryGetProperty("value", out var value))
            {
                continue;
            }

            var dimensional = false;
            string? concept = null;
            string? period = null;
            string unit = string.Empty;
            foreach (var dimension in dimensions.EnumerateObject())
            {
                switch (dimension.Name)
                {
                    case "concept":
                        concept = dimension.Value.GetString();
                        break;
                    case "period":
                        period = dimension.Value.GetString();
                        break;
                    case "unit":
                        unit = dimension.Value.GetString() ?? string.Empty;
                        break;
                    default:
                        dimensional |= !CoreDimensions.Contains(dimension.Name);
                        break;
                }
            }

            if (dimensional || concept is null || period is null || !TryNumber(value, out var number))
            {
                continue;
            }

            var entry = ToEntry(period, number);
            if (entry is null)
            {
                continue;
            }

            report.NonDimensionalFacts++;
            var prefix = concept[..Math.Max(0, concept.IndexOf(':', StringComparison.Ordinal))];
            if (!StandardPrefixes.Contains(prefix))
            {
                report.ExtensionFacts++;
                report.ExtensionConcepts.Add(concept);
                report.ExtensionPrefix ??= prefix;
                if (entry.Start is not null)
                {
                    report.ExtensionDurationFacts.Add((concept, entry.Start, entry.End));
                }
            }

            var shortUnit = unit.Replace("iso4217:", string.Empty, StringComparison.Ordinal).Replace("xbrli:", string.Empty, StringComparison.Ordinal);
            if (unit.StartsWith("iso4217:", StringComparison.Ordinal) && !unit.Contains('/', StringComparison.Ordinal))
            {
                currencies[shortUnit] = currencies.GetValueOrDefault(shortUnit) + 1;
            }

            if (!grouped.TryGetValue((concept, shortUnit), out var list))
            {
                grouped[(concept, shortUnit)] = list = [];
            }

            list.Add(entry);
        }

        foreach (var group in grouped.GroupBy(g => g.Key.Concept))
        {
            report.ByConcept[group.Key] = [.. group.Select(g => (g.Key.Unit, g.Value))];
        }

        report.Currency = currencies.OrderByDescending(c => c.Value).Select(c => c.Key).FirstOrDefault();

        return report;
    }

    private static bool TryNumber(JsonElement value, out decimal number)
    {
        number = 0;

        return value.ValueKind switch
        {
            JsonValueKind.Number => value.TryGetDecimal(out number),
            JsonValueKind.String => decimal.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out number),
            _ => false,
        };
    }

    private static FactEntry? ToEntry(string period, decimal value)
    {
        var parts = period.Split('/');
        if (!DateTime.TryParse(parts[^1], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var end))
        {
            return null;
        }

        var endDay = DateOnly.FromDateTime(end).AddDays(-1);
        DateOnly? start = null;
        if (parts.Length == 2)
        {
            if (!DateTime.TryParse(parts[0], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var from))
            {
                return null;
            }

            start = DateOnly.FromDateTime(from);
        }

        return new FactEntry(start, endDay, value, string.Empty, "ESEF", null, null, null);
    }
}

using System.Text.Json;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// Every ESEF report tags the notes to the financial statements as text blocks (long string facts, concepts named "...Explanatory"): a structure that does not depend on how the report was
/// typeset. This reads the already downloaded xBRL-JSON files and tabulates which text-block concepts exist, in how many reports and how long they are, to see what a section cut could rely on
/// instead of headings. The management report (business model, outlook) is NOT tagged.
/// </summary>
internal static class EsefTextBlocks
{
    public static void Run(int top)
    {
        var folder = Path.Combine(ToolHost.DataFolder(), "fundamentals", "xbrl-org", "json");
        if (!Directory.Exists(folder))
        {
            Console.WriteLine("text blocks: no downloaded xBRL-JSON files (run probe-esef concepts first): NOT MEASURED");

            return;
        }

        var lengths = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        var reports = 0;
        var totalChars = new List<long>();
        foreach (var file in Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal))
        {
            using var document = JsonDocument.Parse(File.ReadAllText(file));
            if (!document.RootElement.TryGetProperty("facts", out var facts))
            {
                continue;
            }

            reports++;
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var fact in facts.EnumerateObject())
            {
                if (fact.Value.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 2000 } text
                    && fact.Value.TryGetProperty("dimensions", out var dimensions) && dimensions.EnumerateObject().All(d => d.Name is "concept" or "entity" or "period" or "unit" or "language")
                    && dimensions.TryGetProperty("concept", out var concept))
                {
                    var name = concept.GetString()!;
                    seen[name] = Math.Max(seen.GetValueOrDefault(name), text.Length);
                }
            }

            foreach (var (name, length) in seen)
            {
                if (!lengths.TryGetValue(name, out var list))
                {
                    lengths[name] = list = [];
                }

                list.Add(length);
            }

            totalChars.Add(seen.Values.Sum(v => (long)v));
        }

        if (reports == 0)
        {
            Console.WriteLine("text blocks: no readable report in the folder: NOT MEASURED");

            return;
        }

        Console.WriteLine($"\ntagged text blocks (non-dimensional string facts over 2,000 chars, markup included) in {reports} downloaded reports; the longest instance per concept and report; tokens are chars / 3.5 (estimate)");
        Console.WriteLine($"  per report, all text blocks together: median {totalChars.Order().ElementAt(totalChars.Count / 2) / 3.5:N0} estimated tokens");
        foreach (var (name, list) in lengths.OrderByDescending(l => l.Value.Count).Take(top))
        {
            var sorted = list.Order().ToList();
            Console.WriteLine($"  {100.0 * list.Count / reports,5:0}%  median {sorted[sorted.Count / 2] / 3.5,8:N0} tokens  {name}");
        }
    }
}

using System.Text;

namespace Mottainai.Web.Application.Market.Official;

/// <summary>Splits a section's text into parts that fit a token budget, on line boundaries (a line longer than the budget is cut where it must be). Deterministic: the same text always gives the same parts, so a part number means the same thing every time.</summary>
public static class FilingTextChunker
{
    /// <summary>The most an answer carries: about eight thousand tokens.</summary>
    public const int ReadingBudgetTokens = 8_000;

    public static IReadOnlyList<string> Chunk(string text, int maxTokens = ReadingBudgetTokens)
    {
        var maxChars = Math.Max(200, maxTokens * 4);
        var parts = new List<string>();
        var current = new StringBuilder();
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine;
            while (line.Length > maxChars)
            {
                Flush();
                parts.Add(line[..maxChars]);
                line = line[maxChars..];
            }

            if (current.Length + line.Length + 1 > maxChars)
            {
                Flush();
            }

            if (current.Length > 0)
            {
                current.Append('\n');
            }

            current.Append(line);
        }

        Flush();

        return parts.Count == 0 ? [string.Empty] : parts;

        void Flush()
        {
            if (current.Length > 0)
            {
                parts.Add(current.ToString());
                current.Clear();
            }
        }
    }
}

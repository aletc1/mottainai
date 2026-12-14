using System.Text.RegularExpressions;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// Cuts a 10-K into Item 1 (business), Item 1A (risk factors) and Item 7 (management's discussion). Every "Item N" line of the text is a candidate; the table of contents lists them too,
/// so for each wanted item the candidate followed by the longest stretch before the next item line is the real section.
/// </summary>
internal static partial class TenKSections
{
    private static readonly string[] Wanted = ["1", "1a", "7"];

    public static List<SectionCut> Cut(string text)
    {
        var headings = ItemLine().Matches(text).Select(m => (Key: m.Groups[1].Value.ToLowerInvariant(), m.Index, Heading: m.Value.Trim())).ToList();
        var result = new List<SectionCut>();
        foreach (var key in Wanted)
        {
            SectionCut? best = null;
            for (var i = 0; i < headings.Count; i++)
            {
                if (headings[i].Key != key)
                {
                    continue;
                }

                var next = headings.Skip(i + 1).FirstOrDefault(h => h.Key != key);
                var end = next == default ? text.Length : next.Index;
                var cut = new SectionCut(key, headings[i].Index, end - headings[i].Index, headings[i].Heading.Length > 80 ? headings[i].Heading[..80] : headings[i].Heading);
                if (best is null || cut.Length > best.Length)
                {
                    best = cut;
                }
            }

            if (best is not null)
            {
                result.Add(best);
            }
        }

        return result;
    }

    [GeneratedRegex(@"^\s*item\s*(\d{1,2}[abc]?)\s*[\.\:\-–—\|]?\s*[^\n]{0,120}$", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex ItemLine();
}

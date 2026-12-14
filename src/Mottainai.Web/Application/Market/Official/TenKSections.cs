using System.Text.RegularExpressions;

namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// Cuts a 10-K into Item 1 (business), Item 1A (risk factors) and Item 7 (management's discussion). Every "Item N" line of the text is a candidate; the table of contents lists them too, so for each
/// wanted item the candidate followed by the longest stretch before the next item line is the real section (INV-3 section 12: 30 of 30 filings sampled).
/// </summary>
public static partial class TenKSections
{
    /// <summary>A section shorter than this is a table-of-contents line or a cross-reference, not a section.</summary>
    public const int MinimumLength = 1_500;

    private static readonly (string Number, string Key)[] Wanted = [("1", "item-1"), ("1a", "item-1a"), ("7", "item-7")];

    public static IReadOnlyList<FilingSectionCut> Cut(string text)
    {
        var headings = ItemLine().Matches(text).Select(m => (Number: m.Groups[1].Value.ToLowerInvariant(), m.Index, Heading: m.Value.Trim())).ToList();
        var result = new List<FilingSectionCut>();
        foreach (var (number, key) in Wanted)
        {
            (int Start, int Length, string Heading)? best = null;
            for (var i = 0; i < headings.Count; i++)
            {
                if (headings[i].Number != number)
                {
                    continue;
                }

                var next = headings.Skip(i + 1).FirstOrDefault(h => h.Number != number);
                var end = next == default ? text.Length : next.Index;
                if (best is null || end - headings[i].Index > best.Value.Length)
                {
                    best = (headings[i].Index, end - headings[i].Index, headings[i].Heading);
                }
            }

            if (best is { } found && found.Length >= MinimumLength)
            {
                result.Add(new FilingSectionCut(key, found.Heading.Length > 120 ? found.Heading[..120] : found.Heading, text.Substring(found.Start, found.Length).Trim()));
            }
        }

        return result;
    }

    [GeneratedRegex(@"^\s*item\s*(\d{1,2}[abc]?)\s*[\.\:\-–—\|]?\s*[^\n]{0,120}$", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex ItemLine();
}

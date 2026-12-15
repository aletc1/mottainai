using System.Text.RegularExpressions;

namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// A search of a stored filing by words, with no index and no model: each part (the same parts <see cref="FilingTextChunker"/> serves) is scored by how many of the words it holds and how often, and the
/// best few are returned with the stretch around the words. Case and accents are ignored. Third-party text goes in and comes out unchanged: nothing here interprets it.
/// </summary>
public static partial class FilingSearch
{
    public const int MaxQueryLength = 200;
    public const int ExcerptChars = 1_600;

    private static readonly HashSet<string> Stop = new(StringComparer.Ordinal) { "the", "and", "for", "that", "with", "from", "are", "was", "has", "have", "this", "its", "del", "los", "las", "una", "por", "con", "que", "der", "die", "und", "les", "des", "est", "pour" };

    public static IReadOnlyList<string> Terms(string query) =>
        [.. WordPattern().Matches(Fold(query)).Select(m => m.Value).Where(w => w.Length >= 3 && !Stop.Contains(w)).Distinct(StringComparer.Ordinal).Take(8)];

    public static IReadOnlyList<FilingMatch> Search(IEnumerable<(string Key, string Heading, string Text)> sections, string query, int top = 5)
    {
        var terms = Terms(query);
        if (terms.Count == 0)
        {
            return [];
        }

        var matches = new List<FilingMatch>();
        foreach (var (key, heading, text) in sections)
        {
            var parts = FilingTextChunker.Chunk(text);
            for (var i = 0; i < parts.Count; i++)
            {
                var folded = Fold(parts[i]);
                var counts = terms.Select(t => Count(folded, t)).ToList();
                var distinct = counts.Count(c => c > 0);
                if (distinct == 0)
                {
                    continue;
                }

                var score = distinct * 3 + counts.Sum(c => Math.Min(c, 5));
                matches.Add(new FilingMatch(key, heading, i + 1, parts.Count, Excerpt(parts[i], folded, terms), score));
            }
        }

        return [.. matches.OrderByDescending(m => m.Score).ThenBy(m => m.SectionKey, StringComparer.Ordinal).ThenBy(m => m.Part).Take(top)];
    }

    /// <summary>Lower case without accents, so "riesgo", "Riesgo" and "riésgo" meet; the length of each character is kept (it only removes a combining mark of a precomposed letter, never changes the count), so positions in the folded text are positions in the original.</summary>
    public static string Fold(string text)
    {
        var chars = text.ToLowerInvariant().ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = chars[i] switch
            {
                'á' or 'à' or 'â' or 'ä' or 'ã' => 'a',
                'é' or 'è' or 'ê' or 'ë' => 'e',
                'í' or 'ì' or 'î' or 'ï' => 'i',
                'ó' or 'ò' or 'ô' or 'ö' or 'õ' => 'o',
                'ú' or 'ù' or 'û' or 'ü' => 'u',
                'ñ' => 'n',
                'ç' => 'c',
                _ => chars[i],
            };
        }

        return new string(chars);
    }

    private static int Count(string haystack, string term)
    {
        var (count, at) = (0, 0);
        while ((at = haystack.IndexOf(term, at, StringComparison.Ordinal)) >= 0)
        {
            count++;
            at += term.Length;
        }

        return count;
    }

    private static string Excerpt(string original, string folded, IReadOnlyList<string> terms)
    {
        var first = terms.Select(t => folded.IndexOf(t, StringComparison.Ordinal)).Where(i => i >= 0).DefaultIfEmpty(0).Min();
        var start = Math.Max(0, first - ExcerptChars / 4);
        var length = Math.Min(ExcerptChars, original.Length - start);

        return original.Substring(start, length);
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+", RegexOptions.CultureInvariant)]
    private static partial Regex WordPattern();
}

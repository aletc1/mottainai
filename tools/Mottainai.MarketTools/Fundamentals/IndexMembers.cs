using System.Text.Json;
using System.Text.RegularExpressions;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// IBEX 35 and EURO STOXX 50 members for the coverage measure (the seed only has the indices themselves). The lists are built from the component tables of the indices' public Wikipedia
/// pages, then each company's ISIN (P946) and LEI (P1278) come from Wikidata. They are written to <c>.market-data/index-members.json</c> (git-ignored), reviewed by a person, and the
/// report states the date and the counts. They are a sample of "well-known European blue chips", not the providers' official composition.
/// </summary>
internal static partial class IndexMembers
{
    private static readonly (string Index, string Page, string Heading)[] Sources = [("IBEX 35", "IBEX_35", "Components"), ("EURO STOXX 50", "EURO_STOXX_50", "Composition")];

    public static string Path() => System.IO.Path.Combine(ToolHost.DataFolder(), "index-members.json");

    public static List<IndexMember> Read() => File.Exists(Path()) ? JsonSerializer.Deserialize<List<IndexMember>>(File.ReadAllText(Path())) ?? [] : [];

    public static async Task<int> BuildAsync(SourceClient wiki, bool refresh, CancellationToken cancellationToken)
    {
        var members = new List<IndexMember>();
        foreach (var (index, page, heading) in Sources)
        {
            var text = await wiki.GetTextAsync($"https://en.wikipedia.org/w/api.php?action=parse&page={page}&prop=wikitext&format=json&formatversion=2", $"wikipedia-{page}.json", refresh, cancellationToken);
            if (text is null)
            {
                Console.Error.WriteLine($"{index}: the Wikipedia page is not available; the list is not built.");
                continue;
            }

            var wikitext = JsonDocument.Parse(text).RootElement.GetProperty("parse").GetProperty("wikitext").GetString()!;
            var start = wikitext.IndexOf($"=={heading}==", StringComparison.Ordinal);
            var table = start < 0 ? -1 : wikitext.IndexOf("{|", start, StringComparison.Ordinal);
            var end = table < 0 ? -1 : wikitext.IndexOf("\n|}", table, StringComparison.Ordinal);
            if (end < 0)
            {
                Console.Error.WriteLine($"{index}: the component table was not found on the page.");
                continue;
            }

            var rows = wikitext[table..end].Split("\n|-", StringSplitOptions.RemoveEmptyEntries).Skip(1);
            var companies = new List<(string Title, List<string> Links, List<string> RowIsins)>();
            foreach (var row in rows)
            {
                var links = LinkPattern().Matches(row).Select(m => m.Groups[1].Value.Trim()).Where(l => !l.Contains(':', StringComparison.Ordinal)).Distinct().ToList();
                if (links.Count > 0)
                {
                    companies.Add((links[0], links, [.. IsinPattern().Matches(row).Select(m => m.Value).Distinct()]));
                }
            }

            var resolved = await ResolveAsync(wiki, companies.SelectMany(c => c.Links).Distinct().ToList(), refresh, cancellationToken);
            foreach (var (_, links, rowIsins) in companies)
            {
                var hit = links.Select(l => resolved.GetValueOrDefault(l)).FirstOrDefault(r => r is { Isins.Count: > 0 });
                if (hit is not null)
                {
                    members.Add(new IndexMember(index, hit.Title, [.. hit.Isins.Concat(rowIsins).Distinct()], hit.Lei));
                }
                else if (rowIsins.Count > 0)
                {
                    members.Add(new IndexMember(index, links[0], rowIsins, null));
                }
                else
                {
                    Console.WriteLine($"  {index}: no ISIN found for table row '{links[0]}' (add it by hand to index-members.json)");
                }
            }

            Console.WriteLine($"{index}: {companies.Count} rows in the table, {members.Count(m => m.Index == index)} resolved to a company with an ISIN in Wikidata ({members.Count(m => m.Index == index && m.Lei is not null)} with a LEI)");
        }

        await File.WriteAllTextAsync(Path(), JsonSerializer.Serialize(members), cancellationToken);
        Console.WriteLine($"written to {Path()} (git-ignored). Built {DateTime.UtcNow:yyyy-MM-dd} from the pages' current text: review the counts against the providers' notices before relying on them.");

        return 0;
    }

    private sealed record Resolved(string Title, List<string> Isins, string? Lei);

    private static async Task<Dictionary<string, Resolved>> ResolveAsync(SourceClient wiki, List<string> titles, bool refresh, CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, Resolved>(StringComparer.Ordinal);
        foreach (var chunk in titles.Chunk(40))
        {
            var key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join('|', chunk))))[..16];
            var pages = await wiki.GetTextAsync($"https://en.wikipedia.org/w/api.php?action=query&prop=pageprops&ppprop=wikibase_item&redirects=1&format=json&formatversion=2&titles={Uri.EscapeDataString(string.Join('|', chunk))}", $"wp-pageprops-{key}.json", refresh, cancellationToken);
            if (pages is null)
            {
                continue;
            }

            using var document = JsonDocument.Parse(pages);
            var query = document.RootElement.GetProperty("query");
            var redirects = new Dictionary<string, string>(StringComparer.Ordinal);
            if (query.TryGetProperty("redirects", out var r))
            {
                foreach (var x in r.EnumerateArray())
                {
                    redirects[x.GetProperty("from").GetString()!] = x.GetProperty("to").GetString()!;
                }
            }

            if (query.TryGetProperty("normalized", out var normalized))
            {
                foreach (var x in normalized.EnumerateArray())
                {
                    redirects[x.GetProperty("from").GetString()!] = x.GetProperty("to").GetString()!;
                }
            }

            string Final(string title)
            {
                for (var i = 0; i < 5 && redirects.TryGetValue(title, out var next); i++)
                {
                    title = next;
                }

                return title;
            }

            var titleByTarget = redirects.Keys.GroupBy(Final).ToDictionary(g => g.Key, g => g.ToList());
            var items = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var page in query.GetProperty("pages").EnumerateArray())
            {
                if (page.TryGetProperty("pageprops", out var props) && props.TryGetProperty("wikibase_item", out var qid))
                {
                    var title = page.GetProperty("title").GetString()!;
                    items[title] = qid.GetString()!;
                    foreach (var from in titleByTarget.GetValueOrDefault(title) ?? [])
                    {
                        items[from] = qid.GetString()!;
                    }
                }
            }

            if (items.Count == 0)
            {
                continue;
            }

            var ids = string.Join('|', items.Values.Distinct());
            var entities = await wiki.GetTextAsync($"https://www.wikidata.org/w/api.php?action=wbgetentities&ids={ids}&props=claims&format=json", $"wd-entities-{key}.json", refresh, cancellationToken);
            if (entities is null)
            {
                continue;
            }

            using var entityDocument = JsonDocument.Parse(entities);
            foreach (var (title, qid) in items)
            {
                if (!entityDocument.RootElement.GetProperty("entities").TryGetProperty(qid, out var entity) || !entity.TryGetProperty("claims", out var claims))
                {
                    continue;
                }

                var isins = Values(claims, "P946");
                result[title] = new Resolved(title, isins, Values(claims, "P1278").FirstOrDefault());
            }
        }

        return result;
    }

    private static List<string> Values(JsonElement claims, string property) =>
        claims.TryGetProperty(property, out var list)
            ? [.. list.EnumerateArray().Select(c => c.TryGetProperty("mainsnak", out var m) && m.TryGetProperty("datavalue", out var d) && d.TryGetProperty("value", out var v) ? v.GetString() : null).OfType<string>()]
            : [];

    [GeneratedRegex(@"\b[A-Z]{2}[A-Z0-9]{9}\d\b")]
    private static partial Regex IsinPattern();

    [GeneratedRegex(@"\[\[([^\]\|#]+)(?:\|[^\]]*)?\]\]")]
    private static partial Regex LinkPattern();
}

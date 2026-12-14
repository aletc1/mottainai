using System.Text.Json;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>Wikidata's industry (P452) of companies, by ISIN (P946), through its public SPARQL endpoint (a few queries of up to 150 ISINs, cached on disk).</summary>
internal static class Wikidata
{
    public sealed record Industry(string Qid, string Label);

    public static async Task<Dictionary<string, List<Industry>>> IndustriesAsync(SourceClient client, IReadOnlyList<string> isins, bool refresh, CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, List<Industry>>(StringComparer.Ordinal);
        foreach (var chunk in isins.Chunk(120))
        {
            var query = $$"""
                SELECT ?isin ?ind ?indLabel WHERE {
                  VALUES ?isin { {{string.Join(' ', chunk.Select(i => $"\"{i}\""))}} }
                  ?item wdt:P946 ?isin .
                  OPTIONAL { ?item wdt:P452 ?ind . }
                  SERVICE wikibase:label { bd:serviceParam wikibase:language "en". }
                }
                """;
            var key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(query)))[..16];
            var text = await client.GetTextAsync($"https://query.wikidata.org/sparql?format=json&query={Uri.EscapeDataString(query)}", $"sparql-{key}.json", refresh, cancellationToken);
            if (text is null)
            {
                continue;
            }

            using var document = JsonDocument.Parse(text);
            foreach (var row in document.RootElement.GetProperty("results").GetProperty("bindings").EnumerateArray())
            {
                var isin = row.GetProperty("isin").GetProperty("value").GetString()!;
                if (!result.TryGetValue(isin, out var list))
                {
                    result[isin] = list = [];
                }

                if (row.TryGetProperty("ind", out var ind))
                {
                    var qid = ind.GetProperty("value").GetString()![(ind.GetProperty("value").GetString()!.LastIndexOf('/') + 1)..];
                    list.Add(new Industry(qid, row.TryGetProperty("indLabel", out var label) ? label.GetProperty("value").GetString() ?? qid : qid));
                }
            }
        }

        return result;
    }

    /// <summary>The LEI (P1278) Wikidata states for an ISIN (P946), where it does.</summary>
    public static async Task<Dictionary<string, string>> LeisAsync(SourceClient client, IReadOnlyList<string> isins, bool refresh, CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var chunk in isins.Chunk(120))
        {
            var query = $$"""
                SELECT ?isin ?lei WHERE {
                  VALUES ?isin { {{string.Join(' ', chunk.Select(i => $"\"{i}\""))}} }
                  ?item wdt:P946 ?isin ; wdt:P1278 ?lei .
                }
                """;
            var key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(query)))[..16];
            var text = await client.GetTextAsync($"https://query.wikidata.org/sparql?format=json&query={Uri.EscapeDataString(query)}", $"sparql-lei-{key}.json", refresh, cancellationToken);
            if (text is null)
            {
                continue;
            }

            using var document = JsonDocument.Parse(text);
            foreach (var row in document.RootElement.GetProperty("results").GetProperty("bindings").EnumerateArray())
            {
                result[row.GetProperty("isin").GetProperty("value").GetString()!] = row.GetProperty("lei").GetProperty("value").GetString()!;
            }
        }

        return result;
    }
}

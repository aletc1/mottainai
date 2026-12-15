using System.Text.Json;
using System.Text.RegularExpressions;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>
/// Wikidata's SPARQL endpoint: one query per batch of ISINs, <c>?item wdt:P946 ?isin ; wdt:P452 ?industry</c>. The ISINs are checked to be ISINs before they go into the query text (they are the only
/// thing interpolated), and only Q-numbers are read from the answer. Own lane, one request every few seconds, GET only, and no query or answer in a log.
/// </summary>
public sealed partial class WikidataIndustrySource(HttpClient http) : IWikidataIndustrySource
{
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> GetIndustriesAsync(IReadOnlyList<string> isins, CancellationToken cancellationToken)
    {
        var valid = isins.Where(i => IsinShape().IsMatch(i)).Distinct(StringComparer.Ordinal).ToList();
        if (valid.Count == 0)
        {
            return new Dictionary<string, IReadOnlyList<string>>();
        }

        var query = $$"""
            SELECT ?isin ?ind WHERE {
              VALUES ?isin { {{string.Join(' ', valid.Select(i => $"\"{i}\""))}} }
              ?item wdt:P946 ?isin ; wdt:P452 ?ind .
            }
            """;
        using var document = await MarketHttp.SendForJsonAsync(http, MarketSources.WikidataQuery, new HttpRequestMessage(HttpMethod.Get, $"sparql?format=json&query={Uri.EscapeDataString(query)}"), cancellationToken);
        var found = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        try
        {
            foreach (var row in document.RootElement.GetProperty("results").GetProperty("bindings").EnumerateArray())
            {
                var isin = row.GetProperty("isin").GetProperty("value").GetString();
                var item = row.GetProperty("ind").GetProperty("value").GetString();
                var qid = item is null ? null : item[(item.LastIndexOf('/') + 1)..];
                if (isin is null || qid is null || !QidShape().IsMatch(qid))
                {
                    continue;
                }

                if (!found.TryGetValue(isin, out var list))
                {
                    found[isin] = list = [];
                }

                if (!list.Contains(qid, StringComparer.Ordinal))
                {
                    list.Add(qid);
                }
            }
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException or JsonException)
        {
            throw new MarketSourceException(MarketSources.WikidataQuery, "schema-changed");
        }

        return found.ToDictionary(f => f.Key, f => (IReadOnlyList<string>)f.Value.Order(StringComparer.Ordinal).ToList(), StringComparer.Ordinal);
    }

    [GeneratedRegex(@"^[A-Z]{2}[A-Z0-9]{9}[0-9]$", RegexOptions.CultureInvariant)]
    private static partial Regex IsinShape();

    [GeneratedRegex(@"^Q[0-9]{1,12}$", RegexOptions.CultureInvariant)]
    private static partial Regex QidShape();
}

using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>OpenFIGI's ISIN → listings mapping (official, free; a key raises the limits). Without a key a request carries 10 ISINs, with one 100.</summary>
public sealed class OpenFigiSymbolResolver(HttpClient http, IOptions<MarketOptions> options) : ISymbolResolver
{
    public async Task<IReadOnlyList<IReadOnlyList<FigiListing>>> ResolveIsinsAsync(IReadOnlyList<string> isins, CancellationToken cancellationToken)
    {
        var key = options.Value.OpenFigi.ApiKey;
        var results = new List<IReadOnlyList<FigiListing>>(isins.Count);
        foreach (var batch in isins.Chunk(string.IsNullOrWhiteSpace(key) ? 10 : 100))
        {
            var body = JsonSerializer.Serialize(batch.Select(isin => new { idType = "ID_ISIN", idValue = isin }));
            using var request = new HttpRequestMessage(HttpMethod.Post, "v3/mapping") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            if (!string.IsNullOrWhiteSpace(key))
            {
                request.Headers.Add("X-OPENFIGI-APIKEY", key);
            }

            using var document = await MarketHttp.SendForJsonAsync(http, MarketSources.OpenFigi, request, cancellationToken);
            var parsed = Parse(document);
            if (parsed.Count != batch.Length)
            {
                throw new MarketSourceException(MarketSources.OpenFigi, "schema-changed");
            }

            results.AddRange(parsed);
        }

        return results;
    }

    /// <summary>One entry per ISIN asked: <c>{"data": [...]}</c> or <c>{"warning": "No identifier found."}</c> (an empty list).</summary>
    public static IReadOnlyList<IReadOnlyList<FigiListing>> Parse(JsonDocument document)
    {
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new MarketSourceException(MarketSources.OpenFigi, "schema-changed");
        }

        var results = new List<IReadOnlyList<FigiListing>>();
        foreach (var entry in document.RootElement.EnumerateArray())
        {
            JsonElement? e = entry;
            results.Add([.. e.Get("data").Items().Select(d =>
            {
                JsonElement? item = d;
                return new FigiListing(item.Get("figi").Text() ?? string.Empty, item.Get("name").Text(), item.Get("ticker").Text(), item.Get("exchCode").Text(), item.Get("securityType").Text(), item.Get("marketSector").Text());
            })]);
        }

        return results;
    }
}

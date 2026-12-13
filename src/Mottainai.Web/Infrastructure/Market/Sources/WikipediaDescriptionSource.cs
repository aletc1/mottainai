using System.Text.Json;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>
/// The "Sobre el activo" text. The Wikidata entity is found by its ISIN (property P946) unless a curated id is given; its Spanish Wikipedia page is read through
/// the REST summary (English when there is no Spanish page). Wikipedia text is CC BY-SA: the page address travels with it.
/// </summary>
public sealed class WikipediaDescriptionSource(HttpClient http, IOptions<MarketOptions> options) : IAssetDescriptionSource
{
    private const string Source = MarketSources.Wikipedia;
    private static readonly string[] Languages = ["es", "en"];

    public async Task<AssetDescription?> GetAsync(string? isin, string? wikidataId, CancellationToken cancellationToken)
    {
        var settings = options.Value.Source(Source);
        var wikidata = settings.WikidataUrl!.TrimEnd('/');
        var id = wikidataId;
        if (id is null && !string.IsNullOrWhiteSpace(isin))
        {
            using var search = await GetJsonAsync($"{wikidata}/w/api.php?action=query&list=search&srsearch={Uri.EscapeDataString($"haswbstatement:P946={isin}")}&format=json", cancellationToken);
            id = ParseSearch(search);
        }

        if (id is null)
        {
            return null;
        }

        using var entity = await GetJsonAsync($"{wikidata}/w/api.php?action=wbgetentities&ids={Uri.EscapeDataString(id)}&props=sitelinks&sitefilter=eswiki%7Cenwiki&format=json", cancellationToken);
        var titles = ParseSitelinks(entity, id);
        foreach (var language in Languages)
        {
            if (!titles.TryGetValue(language, out var title))
            {
                continue;
            }

            using var summary = await GetJsonAsync($"{settings.ArticleUrl!.Replace("{language}", language, StringComparison.Ordinal).TrimEnd('/')}/api/rest_v1/page/summary/{Uri.EscapeDataString(title.Replace(' ', '_'))}", cancellationToken);
            if (ParseSummary(summary, language, id) is { } description)
            {
                return description;
            }
        }

        return null;
    }

    public static string? ParseSearch(JsonDocument document) =>
        document.RootElement.Get("query").Get("search").At(0).Get("title").Text();

    public static IReadOnlyDictionary<string, string> ParseSitelinks(JsonDocument document, string id)
    {
        var links = document.RootElement.Get("entities").Get(id).Get("sitelinks");
        var titles = new Dictionary<string, string>();
        foreach (var language in Languages)
        {
            if (links.Get($"{language}wiki").Get("title").Text() is { } title)
            {
                titles[language] = title;
            }
        }

        return titles;
    }

    public static AssetDescription? ParseSummary(JsonDocument document, string language, string wikidataId)
    {
        JsonElement? root = document.RootElement;
        var text = root.Get("extract").Text();
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return new AssetDescription(language, root.Get("title").Text() ?? string.Empty, text, root.Get("content_urls").Get("desktop").Get("page").Text() ?? string.Empty, wikidataId);
    }

    // Absolute addresses: one client reaches Wikidata and both Wikipedias.
    private Task<JsonDocument> GetJsonAsync(string address, CancellationToken cancellationToken) =>
        MarketHttp.SendForJsonAsync(http, Source, new HttpRequestMessage(HttpMethod.Get, address), cancellationToken);
}

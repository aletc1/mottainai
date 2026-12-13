using System.Text.Json;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>Finnhub's company profile by ISIN (official API, free key). The key travels in a header, never in the URL.</summary>
public sealed class FinnhubProfileSource(HttpClient http, IOptions<MarketOptions> options) : ICompanyProfileSource
{
    public string Source => MarketSources.Finnhub;

    public async Task<CompanyProfile?> GetProfileAsync(string isin, string? symbol, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.Finnhub.ApiKey))
        {
            throw new MarketSourceException(Source, "not-configured");
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, $"api/v1/stock/profile2?isin={Uri.EscapeDataString(isin)}");
        request.Headers.Add("X-Finnhub-Token", options.Value.Finnhub.ApiKey);
        using var document = await MarketHttp.SendForJsonAsync(http, Source, request, cancellationToken);

        return Parse(document);
    }

    /// <summary>An unknown instrument is an empty object <c>{}</c>.</summary>
    public static CompanyProfile? Parse(JsonDocument document)
    {
        JsonElement? root = document.RootElement;
        if (root is not { ValueKind: JsonValueKind.Object })
        {
            throw new MarketSourceException(MarketSources.Finnhub, "schema-changed");
        }

        if (root.Get("name").Text() is not { Length: > 0 } name)
        {
            return null;
        }

        return new CompanyProfile(MarketSources.Finnhub, name, null, root.Get("finnhubIndustry").Text(), root.Get("country").Text(), root.Get("logo").Text(), root.Get("weburl").Text());
    }
}

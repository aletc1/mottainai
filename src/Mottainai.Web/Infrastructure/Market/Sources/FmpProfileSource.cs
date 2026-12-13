using System.Text.Json;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>Financial Modeling Prep's profile by symbol (official API, free key, very limited plan): the fallback for sector and country.</summary>
public sealed class FmpProfileSource(HttpClient http, IOptions<MarketOptions> options) : ICompanyProfileSource
{
    public string Source => MarketSources.Fmp;

    public async Task<CompanyProfile?> GetProfileAsync(string isin, string? symbol, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.Fmp.ApiKey))
        {
            throw new MarketSourceException(Source, "not-configured");
        }

        if (string.IsNullOrWhiteSpace(symbol))
        {
            return null;
        }

        // FMP only takes the key as a query parameter; the client has no logger and the HTTP trace instrumentation redacts the query (ServiceDefaults), so the URL is not written anywhere.
        using var request = new HttpRequestMessage(HttpMethod.Get, $"stable/profile?symbol={Uri.EscapeDataString(symbol)}&apikey={Uri.EscapeDataString(options.Value.Fmp.ApiKey)}");
        using var document = await MarketHttp.SendForJsonAsync(http, Source, request, cancellationToken);

        return Parse(document);
    }

    public static CompanyProfile? Parse(JsonDocument document)
    {
        JsonElement? root = document.RootElement;
        if (root is { ValueKind: JsonValueKind.Object })
        {
            // An error object (limit reached, plan restriction) instead of a list.
            throw new MarketSourceException(MarketSources.Fmp, "rate-limited");
        }

        if (root is not { ValueKind: JsonValueKind.Array })
        {
            throw new MarketSourceException(MarketSources.Fmp, "schema-changed");
        }

        var item = root.At(0);

        return item is null
            ? null
            : new CompanyProfile(MarketSources.Fmp, item.Get("companyName").Text(), item.Get("sector").Text(), item.Get("industry").Text(), item.Get("country").Text(), item.Get("image").Text(), item.Get("website").Text());
    }
}

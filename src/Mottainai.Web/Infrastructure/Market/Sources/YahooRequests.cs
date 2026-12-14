using System.Text.Json;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>
/// The one way every Yahoo client makes a call: refused when <c>Market:AllowPersonalUseSources</c> is off (Yahoo's terms allow personal use only, so the fundamentals are governed by the
/// switch exactly as the prices are), the crumb attached when the endpoint needs it, and a rejected crumb renewed once.
/// </summary>
internal static class YahooRequests
{
    public static async Task<JsonDocument> GetJsonAsync(HttpClient http, YahooSession session, IOptions<MarketOptions> options, string source, string path, bool withCrumb, CancellationToken cancellationToken)
    {
        if (!options.Value.AllowPersonalUseSources)
        {
            throw new MarketSourceException(source, "personal-use-disabled");
        }

        var cookieUrl = options.Value.Source(MarketSources.Yahoo).CookieUrl!;
        for (var attempt = 0; ; attempt++)
        {
            var target = path;
            if (withCrumb)
            {
                var crumb = await session.GetCrumbAsync(http, cookieUrl, cancellationToken);
                target += (path.Contains('?', StringComparison.Ordinal) ? "&" : "?") + "crumb=" + Uri.EscapeDataString(crumb);
            }

            try
            {
                return await MarketHttp.SendForJsonAsync(http, source, new HttpRequestMessage(HttpMethod.Get, target), cancellationToken);
            }
            catch (MarketSourceException ex) when (withCrumb && attempt == 0 && ex.Code == "unauthorised")
            {
                // The crumb expired: renew it once.
                session.Invalidate();
            }
        }
    }
}

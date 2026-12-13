using System.Globalization;
using System.Xml.Linq;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>The ECB euro foreign exchange reference rates (official, free): the latest day, or the whole history since 1999.</summary>
public sealed class EcbFxRateSource(HttpClient http) : IFxRateSource
{
    public Task<IReadOnlyList<FxRatesDay>> GetLatestAsync(CancellationToken cancellationToken) => GetAsync("stats/eurofxref/eurofxref-daily.xml", cancellationToken);

    public Task<IReadOnlyList<FxRatesDay>> GetHistoryAsync(CancellationToken cancellationToken) => GetAsync("stats/eurofxref/eurofxref-hist.xml", cancellationToken);

    public static IReadOnlyList<FxRatesDay> Parse(string xml)
    {
        XDocument document;
        try
        {
            document = XDocument.Parse(xml);
        }
        catch (System.Xml.XmlException)
        {
            throw new MarketSourceException(MarketSources.Ecb, "schema-changed");
        }

        // Matched by local name: the document uses two namespaces.
        var days = new List<FxRatesDay>();
        foreach (var day in document.Descendants().Where(e => e.Name.LocalName == "Cube" && e.Attribute("time") is not null))
        {
            var rates = new Dictionary<string, decimal>();
            foreach (var cube in day.Elements().Where(e => e.Name.LocalName == "Cube"))
            {
                if (cube.Attribute("currency")?.Value is { } currency
                    && decimal.TryParse(cube.Attribute("rate")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var rate))
                {
                    rates[currency] = rate;
                }
            }

            if (DateOnly.TryParseExact(day.Attribute("time")!.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) && rates.Count > 0)
            {
                days.Add(new FxRatesDay(date, rates));
            }
        }

        return days.Count == 0 ? throw new MarketSourceException(MarketSources.Ecb, "schema-changed") : [.. days.OrderBy(d => d.Date)];
    }

    private async Task<IReadOnlyList<FxRatesDay>> GetAsync(string path, CancellationToken cancellationToken) =>
        Parse(await MarketHttp.SendForTextAsync(http, MarketSources.Ecb, new HttpRequestMessage(HttpMethod.Get, path), cancellationToken));
}

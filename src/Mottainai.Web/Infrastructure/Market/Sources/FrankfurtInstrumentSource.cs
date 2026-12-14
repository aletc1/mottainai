using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>Börse Frankfurt's "All tradable instruments" CSV (public, daily): the foreign shares Xetra does not list. Its own client, pace and health record.</summary>
public sealed class FrankfurtInstrumentSource(HttpClient http, IOptions<MarketOptions> options) : IFrankfurtInstrumentSource
{
    public Task<IReadOnlyList<XetraInstrument>> GetAllAsync(CancellationToken cancellationToken) =>
        TradableInstrumentsCsv.FetchAsync(http, MarketSources.Frankfurt, options, cancellationToken);

    public static IReadOnlyList<XetraInstrument> Parse(string csv) => TradableInstrumentsCsv.Parse(csv, MarketSources.Frankfurt);
}

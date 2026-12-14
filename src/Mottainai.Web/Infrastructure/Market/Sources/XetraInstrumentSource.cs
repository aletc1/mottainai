using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>Deutsche Börse's "All tradable instruments" CSV for Xetra (official, free). Reading and parsing are shared with the Frankfurt file (<see cref="TradableInstrumentsCsv"/>).</summary>
public sealed class XetraInstrumentSource(HttpClient http, IOptions<MarketOptions> options) : IXetraInstrumentSource
{
    public Task<IReadOnlyList<XetraInstrument>> GetAllAsync(CancellationToken cancellationToken) =>
        TradableInstrumentsCsv.FetchAsync(http, MarketSources.Xetra, options, cancellationToken);

    public static string? FindCsvLink(string html, string pageUrl) => TradableInstrumentsCsv.FindCsvLink(html, pageUrl);

    public static IReadOnlyList<XetraInstrument> Parse(string csv) => TradableInstrumentsCsv.Parse(csv, MarketSources.Xetra);
}

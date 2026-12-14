using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>
/// Yahoo Finance's fundamentals: the annual time series (no crumb) and the quoteSummary modules (crumb) of one symbol, two calls on a lane of their own. Personal use only, behind
/// <c>Market:AllowPersonalUseSources</c> like the prices. A symbol Yahoo does not know is <c>not-found</c>; a quoteSummary that is not there leaves the snapshot empty rather than failing.
/// </summary>
public sealed class YahooFundamentalsSource(HttpClient http, YahooSession session, IOptions<MarketOptions> options, TimeProvider clock) : IFundamentalsSource
{
    private const string Source = MarketSources.YahooFundamentals;
    private const string Modules = "assetProfile,price,summaryDetail,defaultKeyStatistics,financialData,calendarEvents";

    public async Task<FundamentalsData> GetAsync(string symbol, CancellationToken cancellationToken)
    {
        var encoded = Uri.EscapeDataString(symbol);
        var now = clock.GetUtcNow();
        var path = $"ws/fundamentals-timeseries/v1/finance/timeseries/{encoded}?symbol={encoded}&type={string.Join(',', YahooFundamentalsParser.AnnualTypes())}&merge=false&period1={now.AddYears(-12).ToUnixTimeSeconds()}&period2={now.AddDays(2).ToUnixTimeSeconds()}";
        IReadOnlyList<FundamentalsYear> years;
        using (var series = await YahooRequests.GetJsonAsync(http, session, options, Source, path, withCrumb: false, cancellationToken))
        {
            years = YahooFundamentalsParser.ParseSeries(series);
        }

        FundamentalsSnapshot snapshot;
        try
        {
            using var summary = await YahooRequests.GetJsonAsync(http, session, options, Source, $"v10/finance/quoteSummary/{encoded}?modules={Modules}", withCrumb: true, cancellationToken);
            snapshot = YahooFundamentalsParser.ParseSummary(summary);
        }
        catch (MarketSourceException ex) when (ex.Code == "not-found")
        {
            snapshot = new FundamentalsSnapshot(null, null, null, null, null, null, null, null, null);
        }

        return new FundamentalsData(Source, years, snapshot);
    }
}

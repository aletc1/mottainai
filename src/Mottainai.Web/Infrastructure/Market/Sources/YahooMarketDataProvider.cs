using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>
/// Yahoo Finance through the unofficial endpoints yfinance uses. Personal use only (<c>Market:AllowPersonalUseSources</c>). Calls are paced and retried
/// (GET only) by the pipeline; a rejected crumb is renewed once.
/// </summary>
public sealed class YahooMarketDataProvider(HttpClient http, YahooSession session, IOptions<MarketOptions> options, TimeProvider clock) : IMarketDataProvider
{
    private const string Source = MarketSources.Yahoo;
    private const int QuoteBatchSize = 50;

    public async Task<IReadOnlyList<QuoteSnapshot>> GetQuotesAsync(IReadOnlyList<string> symbols, CancellationToken cancellationToken)
    {
        var quotes = new List<QuoteSnapshot>();
        foreach (var batch in symbols.Chunk(QuoteBatchSize))
        {
            using var document = await GetJsonAsync($"v7/finance/quote?symbols={Uri.EscapeDataString(string.Join(',', batch))}", withCrumb: true, cancellationToken);
            quotes.AddRange(YahooParser.ParseQuotes(document));
        }

        return quotes;
    }

    public async Task<DailyHistory> GetDailyHistoryAsync(string symbol, CancellationToken cancellationToken)
    {
        // Not range=max: with it Yahoo silently answers monthly or quarterly bars whatever the interval says. An explicit period (what yfinance sends) keeps them daily.
        var to = clock.GetUtcNow().ToUnixTimeSeconds();
        using var document = await GetJsonAsync($"v8/finance/chart/{Uri.EscapeDataString(symbol)}?period1=0&period2={to}&interval=1d&events=div", withCrumb: false, cancellationToken);

        return YahooParser.ParseHistory(symbol, document);
    }

    public async Task<IntradaySeries> GetIntradayAsync(string symbol, CancellationToken cancellationToken)
    {
        using var document = await GetJsonAsync($"v8/finance/chart/{Uri.EscapeDataString(symbol)}?range=1d&interval=1m", withCrumb: false, cancellationToken);

        return YahooParser.ParseIntraday(symbol, document);
    }

    public async Task<DividendStats?> GetDividendStatsAsync(string symbol, CancellationToken cancellationToken)
    {
        try
        {
            using var document = await GetJsonAsync($"v10/finance/quoteSummary/{Uri.EscapeDataString(symbol)}?modules=summaryDetail,calendarEvents", withCrumb: true, cancellationToken);

            return YahooParser.ParseDividendStats(document);
        }
        catch (MarketSourceException ex) when (ex.Code == "not-found")
        {
            return null;
        }
    }

    private async Task<System.Text.Json.JsonDocument> GetJsonAsync(string path, bool withCrumb, CancellationToken cancellationToken)
    {
        if (!options.Value.AllowPersonalUseSources)
        {
            throw new MarketSourceException(Source, "personal-use-disabled");
        }

        var cookieUrl = options.Value.Source(Source).CookieUrl!;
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
                return await MarketHttp.SendForJsonAsync(http, Source, new HttpRequestMessage(HttpMethod.Get, target), cancellationToken);
            }
            catch (MarketSourceException ex) when (withCrumb && attempt == 0 && ex.Code == "unauthorised")
            {
                // The crumb expired: renew it once.
                session.Invalidate();
            }
        }
    }
}

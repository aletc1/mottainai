using System.Text.Json;
using Mottainai.Web.Application.Market;

namespace Mottainai.Web.Infrastructure.Market.Sources;

/// <summary>Pure parsers of Yahoo's JSON. A shape that is not the one expected is <c>schema-changed</c>: that is how a break is noticed.</summary>
public static class YahooParser
{
    private const string Source = MarketSources.Yahoo;

    public static DailyHistory ParseHistory(string symbol, JsonDocument document)
    {
        var result = ChartResult(document);
        var meta = result.Get("meta");
        // Yahoo answers coarser bars than asked when it feels like it (range=max): bars of another granularity would corrupt every metric, so they are refused.
        if (meta.Get("dataGranularity").Text() is { } granularity && granularity != "1d")
        {
            throw new MarketSourceException(Source, "schema-changed");
        }

        var offset = meta.Get("gmtoffset").Long() ?? 0;
        var timestamps = result.Get("timestamp");
        var quote = result.Get("indicators").Get("quote").At(0);
        var adjusted = result.Get("indicators").Get("adjclose").At(0).Get("adjclose");

        var (opens, highs, lows, closes, volumes, adjCloses) = (Column(quote.Get("open")), Column(quote.Get("high")), Column(quote.Get("low")), Column(quote.Get("close")), Column(quote.Get("volume")), Column(adjusted));
        var (currency, factor) = MajorUnit(meta.Get("currency").Text());
        var bars = new List<DailyBar>();
        var index = 0;
        foreach (var stamp in timestamps.Items())
        {
            if (At(closes, index) is { } c && JsonElementDate(stamp, offset) is { } date)
            {
                bars.Add(new DailyBar(date, At(opens, index) * factor, At(highs, index) * factor, At(lows, index) * factor, c * factor, (At(adjCloses, index) ?? c) * factor, (long?)At(volumes, index)));
            }

            index++;
        }

        var dividends = new List<DividendEvent>();
        if (result.Get("events").Get("dividends") is { ValueKind: JsonValueKind.Object } events)
        {
            foreach (var entry in events.EnumerateObject())
            {
                JsonElement? value = entry.Value;
                if (value.Get("amount").Decimal() is { } amount && value.Get("date").DateFromUnix(offset) is { } exDate)
                {
                    dividends.Add(new DividendEvent(exDate, amount * factor));
                }
            }
        }

        // Daily bars of a day still in session come with the live price as their last close: the caller decides (the quote is the live figure).
        return new DailyHistory(symbol, currency, meta.Get("fullExchangeName").Text() ?? meta.Get("exchangeName").Text(), bars, [.. dividends.OrderBy(d => d.ExDate)]);
    }

    public static IntradaySeries ParseIntraday(string symbol, JsonDocument document)
    {
        var result = ChartResult(document);
        var meta = result.Get("meta");
        var quote = result.Get("indicators").Get("quote").At(0);

        var (currency, factor) = MajorUnit(meta.Get("currency").Text());
        var bars = new List<IntradayBar>();
        var index = 0;
        foreach (var stamp in result.Get("timestamp").Items())
        {
            var close = quote.Get("close").At(index).Decimal();
            if (close is { } c && stamp.TryGetInt64(out var seconds))
            {
                bars.Add(new IntradayBar(
                    DateTimeOffset.FromUnixTimeSeconds(seconds),
                    (quote.Get("open").At(index).Decimal() ?? c) * factor,
                    (quote.Get("high").At(index).Decimal() ?? c) * factor,
                    (quote.Get("low").At(index).Decimal() ?? c) * factor,
                    c * factor,
                    quote.Get("volume").At(index).Long() ?? 0));
            }

            index++;
        }

        return new IntradaySeries(symbol, currency, bars);
    }

    public static IReadOnlyList<QuoteSnapshot> ParseQuotes(JsonDocument document)
    {
        var response = document.RootElement.Get("quoteResponse");
        if (response.Get("result") is not { ValueKind: JsonValueKind.Array })
        {
            throw new MarketSourceException(Source, "schema-changed");
        }

        var quotes = new List<QuoteSnapshot>();
        foreach (var item in response.Get("result").Items())
        {
            JsonElement? e = item;
            if (e.Get("symbol").Text() is { } symbol && e.Get("regularMarketPrice").Decimal() is { } price)
            {
                var (currency, factor) = MajorUnit(e.Get("currency").Text());
                var (marketCap, _) = YahooFundamentalsParser.ToMajorUnit(e.Get("marketCap").Decimal(), e.Get("currency").Text(), price, e.Get("sharesOutstanding").Decimal());
                quotes.Add(new QuoteSnapshot(
                    symbol,
                    price * factor,
                    e.Get("regularMarketChange").Decimal() * factor,
                    e.Get("regularMarketChangePercent").Decimal(),
                    e.Get("regularMarketDayLow").Decimal() * factor,
                    e.Get("regularMarketDayHigh").Decimal() * factor,
                    e.Get("fiftyTwoWeekLow").Decimal() * factor,
                    e.Get("fiftyTwoWeekHigh").Decimal() * factor,
                    e.Get("regularMarketPreviousClose").Decimal() * factor,
                    e.Get("regularMarketVolume").Long(),
                    e.Get("fullExchangeName").Text() ?? e.Get("exchange").Text(),
                    currency,
                    e.Get("regularMarketTime").Long() is { } t ? DateTimeOffset.FromUnixTimeSeconds(t) : null,
                    marketCap,
                    e.Get("financialCurrency").Text()));
            }
        }

        return quotes;
    }

    /// <summary>The dividend figures of <c>quoteSummary</c>; <c>null</c> when the symbol is known but has none (the modules come back empty).</summary>
    public static DividendStats? ParseDividendStats(JsonDocument document)
    {
        var summary = document.RootElement.Get("quoteSummary");
        if (summary.Get("error") is { } error && error.Get("code").Text() == "Not Found")
        {
            return null;
        }

        var result = summary.Get("result").At(0);
        if (result is null)
        {
            throw new MarketSourceException(Source, "schema-changed");
        }

        var detail = result.Get("summaryDetail");
        // A rate in pence is stored in pounds like every other price (the yield is a ratio and needs no scaling).
        var factor = MajorUnit(detail.Get("currency").Text()).Factor;
        var rate = (detail.Get("dividendRate").Raw() ?? detail.Get("trailingAnnualDividendRate").Raw()) * factor;
        var yield = detail.Get("dividendYield").Raw() ?? detail.Get("trailingAnnualDividendYield").Raw();
        var payout = detail.Get("payoutRatio").Raw();
        var exDate = result.Get("calendarEvents").Get("exDividendDate").Get("raw").DateFromUnix() ?? detail.Get("exDividendDate").Get("raw").DateFromUnix();

        // 0 means "does not pay", which is the same as nothing to show.
        return rate is null or 0 && yield is null or 0 && payout is null or 0 && exDate is null ? null : new DividendStats(rate is 0 ? null : rate, yield is 0 ? null : yield, payout is 0 ? null : payout, exDate);
    }

    /// <summary>London lines are quoted in pence ("GBp", sometimes "GBX"): stored and shown as pounds, because no currency table or formatter reads pence.</summary>
    private static (string? Currency, decimal Factor) MajorUnit(string? currency) =>
        currency switch
        {
            "GBp" or "GBX" => ("GBP", 0.01m),
            "ZAc" => ("ZAR", 0.01m),
            "ILA" => ("ILS", 0.01m),
            _ => (currency, 1m),
        };

    // JsonElement's array indexer walks from the start: a column of 11,000 daily bars is read once into a list instead.
    private static List<decimal?> Column(JsonElement? array) => [.. array.Items().Select(e => ((JsonElement?)(e.ValueKind == JsonValueKind.Null ? null : e)).Decimal())];

    private static decimal? At(List<decimal?> column, int index) => index < column.Count ? column[index] : null;

    private static DateOnly? JsonElementDate(JsonElement stamp, long offset) =>
        stamp.TryGetInt64(out var seconds) ? DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(seconds + offset).UtcDateTime) : null;

    private static JsonElement? ChartResult(JsonDocument document)
    {
        var chart = document.RootElement.Get("chart");
        if (chart.Get("error") is { } error)
        {
            throw new MarketSourceException(Source, error.Get("code").Text() == "Not Found" ? "not-found" : "schema-changed");
        }

        return chart.Get("result").At(0) ?? throw new MarketSourceException(Source, "schema-changed");
    }
}

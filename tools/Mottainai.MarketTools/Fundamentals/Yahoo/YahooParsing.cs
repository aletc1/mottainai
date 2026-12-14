using System.Globalization;
using System.Text.Json;

namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>What a fundamentals time series says: per figure, the value of each period end, and the currency of the accounts.</summary>
internal sealed class SeriesResult
{
    public Dictionary<string, SortedDictionary<DateOnly, decimal>> Values { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, string> Currencies { get; } = new(StringComparer.Ordinal);

    public string? ErrorCode { get; set; }

    public int Years(string figure) => Values.TryGetValue(figure, out var v) ? v.Count : 0;

    public string? Currency => Currencies.Values.GroupBy(c => c).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();

    public decimal? Latest(string figure) => Values.TryGetValue(figure, out var v) && v.Count > 0 ? v.Last().Value : null;
}

internal sealed record QuoteInfo(string Symbol, decimal? MarketCap, string? Currency, string? FinancialCurrency, string? QuoteType, decimal? Price, decimal? Shares, string? Exchange);

internal sealed record SummaryInfo(string? Sector, string? Industry, string? Country, string? FinancialCurrency, string? PriceCurrency, decimal? MarketCap, string? QuoteType, bool HasFinancialData, bool HasKeyStatistics, bool HasCalendar);

/// <summary>Pure readers of Yahoo's answers (the probe's own; the application's parser is written in Stage B).</summary>
internal static class YahooParsing
{
    public static SeriesResult Series(string json, string prefix)
    {
        var result = new SeriesResult();
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("timeseries", out var timeseries))
        {
            result.ErrorCode = "schema-changed";

            return result;
        }

        if (timeseries.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
        {
            result.ErrorCode = error.TryGetProperty("code", out var code) ? code.GetString() : "error";

            return result;
        }

        if (!timeseries.TryGetProperty("result", out var results) || results.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (var entry in results.EnumerateArray())
        {
            if (!entry.TryGetProperty("meta", out var meta) || !meta.TryGetProperty("type", out var types) || types.GetArrayLength() == 0)
            {
                continue;
            }

            var type = types[0].GetString()!;
            if (!entry.TryGetProperty(type, out var points) || points.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var figure = YahooFigure.All.Concat(YahooFigure.DebtParts).FirstOrDefault(f => prefix + f.Type == type)?.Name;
            if (figure is null)
            {
                continue;
            }

            var values = new SortedDictionary<DateOnly, decimal>();
            foreach (var point in points.EnumerateArray())
            {
                if (point.ValueKind != JsonValueKind.Object || !point.TryGetProperty("asOfDate", out var date) || !DateOnly.TryParse(date.GetString(), CultureInfo.InvariantCulture, out var asOf)
                    || !point.TryGetProperty("reportedValue", out var reported) || !reported.TryGetProperty("raw", out var raw) || raw.ValueKind != JsonValueKind.Number)
                {
                    continue;
                }

                values[asOf] = raw.TryGetDecimal(out var d) ? d : (decimal)raw.GetDouble();
                if (point.TryGetProperty("currencyCode", out var currency) && currency.GetString() is { Length: 3 } code && figure != "dilutedShares" && figure != "sharesOutstanding")
                {
                    result.Currencies[figure] = code;
                }
            }

            if (values.Count > 0)
            {
                result.Values[figure] = values;
            }
        }

        return result;
    }

    public static IReadOnlyList<QuoteInfo> Quotes(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("quoteResponse", out var response) || !response.TryGetProperty("result", out var results))
        {
            return [];
        }

        return [.. results.EnumerateArray().Select(r => new QuoteInfo(
            Text(r, "symbol") ?? string.Empty,
            Number(r, "marketCap"),
            Text(r, "currency"),
            Text(r, "financialCurrency"),
            Text(r, "quoteType"),
            Number(r, "regularMarketPrice"),
            Number(r, "sharesOutstanding"),
            Text(r, "fullExchangeName") ?? Text(r, "exchange")))];
    }

    public static SummaryInfo? Summary(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("quoteSummary", out var summary) || !summary.TryGetProperty("result", out var results) || results.ValueKind != JsonValueKind.Array || results.GetArrayLength() == 0)
        {
            return null;
        }

        var root = results[0];
        JsonElement? Module(string name) => root.TryGetProperty(name, out var m) && m.ValueKind == JsonValueKind.Object ? m : null;
        var profile = Module("assetProfile");
        var financial = Module("financialData");
        var price = Module("price");

        return new SummaryInfo(
            profile is { } p ? Text(p, "sector") : null,
            profile is { } p2 ? Text(p2, "industry") : null,
            profile is { } p3 ? Text(p3, "country") : null,
            financial is { } f ? Text(f, "financialCurrency") : null,
            price is { } pr ? Text(pr, "currency") : null,
            price is { } pr2 && pr2.TryGetProperty("marketCap", out var cap) && cap.ValueKind == JsonValueKind.Object ? Number(cap, "raw") : null,
            price is { } pr3 ? Text(pr3, "quoteType") : null,
            financial is not null,
            Module("defaultKeyStatistics") is not null,
            Module("calendarEvents") is not null);
    }

    private static string? Text(JsonElement element, string name) => element.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static decimal? Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? (v.TryGetDecimal(out var d) ? d : (decimal)v.GetDouble()) : null;
}

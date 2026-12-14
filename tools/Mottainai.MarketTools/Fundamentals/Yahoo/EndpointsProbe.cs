using System.Globalization;
using System.Text.Json;

namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>
/// INV-4 step 0, part "endpoints": what each Yahoo endpoint gives on a handful of well-known symbols (one per kind of market), whether it needs the cookie and crumb, how many annual years
/// come back, and whether total debt includes lease liabilities. Symbols are public and only aggregates are printed.
/// </summary>
internal static class EndpointsProbe
{
    private static readonly string[] Symbols = ["AAPL", "SAP.DE", "ITX.MC", "NESN.SW", "7203.T", "0700.HK", "BHP.AX", "SHOP.TO", "005930.KS", "D05.SI"];
    private static readonly string[] Modules = ["assetProfile", "financialData", "defaultKeyStatistics", "price", "summaryDetail", "calendarEvents"];

    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        using var yahoo = new YahooClient(double.Parse(Commands.Option(args, "--rpm") ?? "20", CultureInfo.InvariantCulture));
        var all = YahooFigure.All.Concat(YahooFigure.DebtParts).ToList();
        Console.WriteLine($"== Endpoints on {Symbols.Length} symbols (one per kind of market: US, Germany, Spain, Switzerland, Tokyo, Hong Kong, Sydney, Toronto, Korea, Singapore)");

        var series = new Dictionary<string, SeriesResult>();
        var statuses = new Dictionary<string, int>();
        foreach (var symbol in Symbols)
        {
            var reply = await yahoo.TimeseriesAsync(symbol, "endpoints-annual", YahooFigure.AnnualTypes(all), false, null, cancellationToken);
            statuses[symbol] = reply.Status;
            if (reply.Ok)
            {
                series[symbol] = YahooParsing.Series(reply.Body!, "annual");
            }
        }

        Console.WriteLine($"\ntimeseries, annual, NO cookie or crumb: HTTP {string.Join(", ", statuses.GroupBy(s => s.Value).Select(g => $"{g.Key} x{g.Count()}"))}");
        Console.WriteLine($"{"symbol",-11} {"currency",-8} {"years (min..max over the 20 figures)",-38} core-7 years: {string.Join(" ", YahooFigure.All.Where(f => f.Core).Select(f => f.Name))}");
        foreach (var (symbol, result) in series)
        {
            var years = YahooFigure.All.Select(f => result.Years(f.Name)).ToList();
            var core = YahooFigure.All.Where(f => f.Core).Select(f => result.Years(f.Name));
            Console.WriteLine($"{symbol,-11} {result.Currency ?? "-",-8} {years.Min()}..{years.Max(),-35} {string.Join("     ", core)}");
        }

        Console.WriteLine("\nfigures absent for every symbol: " + (series.Count == 0 ? "n/a" : string.Join(", ", YahooFigure.All.Where(f => series.Values.All(r => r.Years(f.Name) == 0)).Select(f => f.Name).DefaultIfEmpty("none"))));
        Console.WriteLine("figures with fewer than 4 years for some symbol: " + string.Join(", ", YahooFigure.All.Where(f => series.Values.Any(r => r.Years(f.Name) is > 0 and < 4)).Select(f => f.Name).DefaultIfEmpty("none")));
        Console.WriteLine("most recent period end per symbol: " + string.Join(", ", series.Select(s => s.Value.Values.Values.SelectMany(v => v.Keys).DefaultIfEmpty().Max().ToString("yyyy-MM", CultureInfo.InvariantCulture))));

        // Does TotalDebt include leases?
        var includes = 0;
        var excludes = 0;
        foreach (var result in series.Values.Where(r => r.Values.ContainsKey("totalDebt") && r.Values.ContainsKey("longTermDebt")))
        {
            var date = result.Values["totalDebt"].Keys.Max();
            decimal Value(string figure) => result.Values.TryGetValue(figure, out var v) && v.TryGetValue(date, out var x) ? x : 0m;
            var debtOnly = Value("longTermDebt") + Value("currentDebt");
            var withLeases = debtOnly + Value("longTermLeases") + Value("currentLeases");
            var total = Value("totalDebt");
            if (withLeases != debtOnly && Math.Abs(total - withLeases) <= Math.Abs(total - debtOnly))
            {
                includes++;
            }
            else if (withLeases != debtOnly)
            {
                excludes++;
            }
        }

        Console.WriteLine($"\nTotalDebt vs its parts (symbols that have lease parts: {includes + excludes}): equals debt + leases {includes}, equals debt without leases {excludes}");

        // Trailing and the crumb question.
        var trailing = await yahoo.TimeseriesAsync("AAPL", "endpoints-trailing", YahooFigure.TrailingTypes(YahooFigure.All), false, null, cancellationToken);
        Console.WriteLine($"\ntimeseries, trailing types (AAPL): HTTP {trailing.Status}{(trailing.Ok ? $", figures with a trailing value: {YahooParsing.Series(trailing.Body!, "trailing").Values.Count}/{YahooFigure.All.Count}" : string.Empty)}");
        var withCrumb = await yahoo.TimeseriesAsync("SAP.DE", "endpoints-crumb", YahooFigure.AnnualTypes(YahooFigure.All), true, "ts/endpoints-annual-crumb/SAP.DE.json", cancellationToken);
        Console.WriteLine($"timeseries WITH crumb (SAP.DE): HTTP {withCrumb.Status}");

        Console.WriteLine("\nquoteSummary, all six modules in one call, with crumb:");
        foreach (var symbol in Symbols)
        {
            var reply = await yahoo.SummaryAsync(symbol, string.Join(',', Modules), true, $"qs/endpoints-all/{YahooClient.Safe(symbol)}.json", cancellationToken);
            if (!reply.Ok)
            {
                Console.WriteLine($"  {symbol,-11} HTTP {reply.Status}{(reply.NotMeasured ? " (NOT MEASURED)" : string.Empty)}");
                continue;
            }

            using var document = JsonDocument.Parse(reply.Body!);
            var result = document.RootElement.GetProperty("quoteSummary").GetProperty("result")[0];
            var present = Modules.Where(m => result.TryGetProperty(m, out var module) && module.ValueKind == JsonValueKind.Object && module.EnumerateObject().Any()).ToList();
            var info = YahooParsing.Summary(reply.Body!);
            Console.WriteLine($"  {symbol,-11} modules with content: {present.Count}/{Modules.Length} ({string.Join(",", Modules.Except(present).DefaultIfEmpty("none missing"))} missing); sector {(info?.Sector is null ? "-" : "yes")}, industry {(info?.Industry is null ? "-" : "yes")}, financialCurrency {info?.FinancialCurrency ?? "-"}, price currency {info?.PriceCurrency ?? "-"}");
        }

        var noCrumb = await yahoo.SummaryAsync("AAPL", "assetProfile", false, "qs/endpoints-nocrumb/AAPL.json", cancellationToken);
        Console.WriteLine($"\nquoteSummary WITHOUT crumb (AAPL): HTTP {noCrumb.Status}");
        Console.WriteLine($"Yahoo calls made in this part: {yahoo.Requests} (429s: {yahoo.Throttled})");

        return 0;
    }
}

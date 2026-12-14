using System.Globalization;
using System.Text.Json;

namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>
/// INV-4 step 0, part "variants": the endpoints part found that Yahoo returns an empty entry for <c>annualTotalRevenue</c>, <c>annualEBITDA</c>, <c>annualDilutedEPS</c> and
/// <c>annualDilutedAverageShares</c>. This looks for the same figures under other time-series types and other quoteSummary modules (a few calls, a few symbols).
/// </summary>
internal static class VariantsProbe
{
    private static readonly string[] Symbols = ["AAPL", "SAP.DE", "7203.T"];
    private static readonly string[] TimeseriesTypes =
    [
        "annualOperatingRevenue", "annualBasicEPS", "annualBasicAverageShares", "annualNormalizedEBITDA", "annualCostOfRevenue", "annualTotalExpenses",
        "annualNetIncomeCommonStockholders", "annualShareIssued", "annualOrdinarySharesNumber", "annualTotalRevenue", "annualDilutedEPS", "annualDilutedAverageShares",
    ];

    private const string Modules = "earnings,incomeStatementHistory,cashflowStatementHistory,balanceSheetHistory,financialData,defaultKeyStatistics";

    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        using var yahoo = new YahooClient(double.Parse(Commands.Option(args, "--rpm") ?? "6", CultureInfo.InvariantCulture));
        Console.WriteLine($"== Where are revenue, EBITDA, diluted EPS and diluted shares? ({Symbols.Length} symbols, {Symbols.Length * 2} calls at a slow pace)");
        foreach (var symbol in Symbols)
        {
            var reply = await yahoo.TimeseriesAsync(symbol, "variants", TimeseriesTypes, false, null, cancellationToken);
            Console.WriteLine($"\n{symbol}: time series HTTP {reply.Status}{(reply.NotMeasured ? " (NOT MEASURED)" : string.Empty)}");
            if (reply.Ok)
            {
                using var document = JsonDocument.Parse(reply.Body!);
                foreach (var item in document.RootElement.GetProperty("timeseries").GetProperty("result").EnumerateArray())
                {
                    var type = item.GetProperty("meta").GetProperty("type")[0].GetString()!;
                    var count = item.TryGetProperty(type, out var points) ? points.GetArrayLength() : 0;
                    Console.WriteLine($"   {type,-38} {count} points");
                }
            }

            var summary = await yahoo.SummaryAsync(symbol, Modules, true, $"qs/variants/{YahooClient.Safe(symbol)}.json", cancellationToken);
            Console.WriteLine($"{symbol}: quoteSummary HTTP {summary.Status}{(summary.NotMeasured ? " (NOT MEASURED)" : string.Empty)}");
            if (!summary.Ok)
            {
                continue;
            }

            using var doc = JsonDocument.Parse(summary.Body!);
            var result = doc.RootElement.GetProperty("quoteSummary").GetProperty("result")[0];
            foreach (var module in result.EnumerateObject())
            {
                var detail = module.Name switch
                {
                    "earnings" when module.Value.TryGetProperty("financialsChart", out var chart) && chart.TryGetProperty("yearly", out var yearly) => $"financialsChart.yearly: {yearly.GetArrayLength()} years (keys: {string.Join(",", yearly[0].EnumerateObject().Select(p => p.Name))})",
                    "incomeStatementHistory" => $"{(module.Value.TryGetProperty("incomeStatementHistory", out var h) ? h.GetArrayLength() : 0)} statements",
                    "cashflowStatementHistory" => $"{(module.Value.TryGetProperty("cashflowStatements", out var c) ? c.GetArrayLength() : 0)} statements",
                    "balanceSheetHistory" => $"{(module.Value.TryGetProperty("balanceSheetStatements", out var b) ? b.GetArrayLength() : 0)} statements",
                    "financialData" => $"totalRevenue (trailing) {(module.Value.TryGetProperty("totalRevenue", out _) ? "present" : "absent")}",
                    "defaultKeyStatistics" => $"sharesOutstanding {(module.Value.TryGetProperty("sharesOutstanding", out _) ? "present" : "absent")}, impliedSharesOutstanding {(module.Value.TryGetProperty("impliedSharesOutstanding", out _) ? "present" : "absent")}",
                    _ => string.Empty,
                };
                Console.WriteLine($"   {module.Name,-26} {detail}");
            }
        }

        Console.WriteLine($"\nYahoo calls made in this part: {yahoo.Requests} (429s: {yahoo.Throttled})");

        return 0;
    }
}

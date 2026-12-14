using System.Diagnostics;
using System.Globalization;

namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>
/// INV-4 step 0, part "pace" (opt-in, run last: it provokes the 429 on purpose and the laptop's address stays throttled for a while afterwards). Fresh symbols from the coverage sample are asked for
/// at 15, 30, 45 and 60 calls a minute, each step for up to <c>--minutes</c> (default 4) or until the first 429. The result sizes the nightly slice and the combined rate with the price lane.
/// </summary>
internal static class PaceProbe
{
    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        var minutes = double.Parse(Commands.Option(args, "--minutes") ?? "4", CultureInfo.InvariantCulture);
        var symbols = StockResult.Read().Where(r => r.Symbol is not null && r.Status == "ok").Select(r => r.Symbol!).Distinct(StringComparer.Ordinal).ToList();
        Console.WriteLine($"== Pace: {symbols.Count} symbols available; steps of up to {minutes:0.#} min at 15, 30, 45 and 60 calls a minute, stopping at the first 429");
        var next = 0;
        foreach (var rate in new[] { 15, 30, 45, 60 })
        {
            using var yahoo = new YahooClient(rate) { StopAtFirst429 = true };
            var stopwatch = Stopwatch.StartNew();
            var calls = 0;
            while (stopwatch.Elapsed.TotalMinutes < minutes && !yahoo.Blocked && next < symbols.Count)
            {
                var reply = await yahoo.TimeseriesAsync(symbols[next++], "pace", ["annualNetIncome", "annualTotalAssets"], false, $"pace/{rate}-{next}.json", cancellationToken);
                calls++;
                _ = reply;
            }

            Console.WriteLine($"{rate,3}/min: {calls} calls in {stopwatch.Elapsed.TotalMinutes:0.0} min, {(yahoo.Blocked ? "429 after " + yahoo.Requests + " requests: STOP" : "no 429")}");
            if (yahoo.Blocked)
            {
                Console.WriteLine($"=> the first 429 came at {rate}/min after about {yahoo.Requests} requests; stay clearly below this rate for the nightly job.");

                return 0;
            }
        }

        Console.WriteLine("=> no 429 up to 60/min over the steps measured.");

        return 0;
    }
}

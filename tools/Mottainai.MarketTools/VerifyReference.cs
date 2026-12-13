using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.Web.Application.Market;

namespace Mottainai.MarketTools;

/// <summary>
/// Compares what the application computes from live Yahoo data with the values read off the reference screens, to the tolerances of INV-1: the metrics on the price-only basis (the
/// reference says its history is price, not total return), up to the last completed session at or before the screens' date. Local only: the reference values are never committed and
/// the output is the comparison, not raw responses. A mismatch is a finding to explain (window, basis, currency), never a number to tune.
/// </summary>
internal static class VerifyReference
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record Check(string Name, decimal Ours, decimal Reference, decimal Tolerance, bool Relative = false)
    {
        public decimal Difference => Ours - Reference;

        public bool Pass => Math.Abs(Difference) <= (Relative ? Math.Abs(Reference) * Tolerance : Tolerance);
    }

    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        var path = Commands.Option(args, "--reference") ?? Path.Combine(ToolHost.DataFolder(), "reference.json");
        if (!File.Exists(path))
        {
            Console.Error.WriteLine($"No reference file at {path}. It is a list of {{isin, name, symbol, asOf, expected}} read off the reference screens; it stays out of git.");

            return 2;
        }

        var assets = (JsonSerializer.Deserialize<List<ReferenceAsset>>(File.ReadAllText(path), Json) ?? []).Where(a => a.Expected is { Count: > 0 } && a.Symbol is not null).ToList();
        await using var services = ToolHost.BuildServices(args);
        var provider = services.GetRequiredService<IMarketDataProvider>();
        var rates = (await services.GetRequiredService<IFxRateSource>().GetLatestAsync(cancellationToken)).OrderByDescending(d => d.Date).FirstOrDefault();
        var failures = 0;

        foreach (var asset in assets)
        {
            Console.WriteLine($"\n== {asset.Name} ({asset.Symbol}), as of {asset.AsOf}");
            try
            {
                var checks = await CompareAsync(provider, rates, asset, cancellationToken);
                foreach (var check in checks)
                {
                    Console.WriteLine($"  {(check.Pass ? "PASS" : "FAIL")}  {check.Name,-22} ours {Show(check.Ours),12}  reference {Show(check.Reference),12}  diff {Show(check.Difference),10}");
                }

                failures += checks.Count(c => !c.Pass);
                if (args.Contains("--diagnose") && checks.Any(c => !c.Pass))
                {
                    var history = await provider.GetDailyHistoryAsync(asset.Symbol!, cancellationToken);
                    var asOfDate = DateOnly.Parse(asset.AsOf!, CultureInfo.InvariantCulture);
                    Diagnose.Print(history.Bars, asOfDate);
                    Diagnose.Years(history.Bars, asOfDate);
                    if (asset.Expected!.TryGetValue("yearsOfHistory", out var window) && window < 10 && history.Currency is { } native && native != "EUR")
                    {
                        await Diagnose.ReferenceWindowAsync(services.GetRequiredService<IFxRateSource>(), history, asOfDate, window, cancellationToken);
                    }
                }
            }
            catch (MarketSourceException e)
            {
                Console.WriteLine($"  NOT MEASURED  the source answered {e.SourceName}:{e.Code}");
            }
        }

        Console.WriteLine($"\n{(failures == 0 ? "All compared values are within tolerance." : $"{failures} value(s) outside tolerance: explain each one in docs/market-data.md before accepting it.")}");

        return failures == 0 ? 0 : 1;
    }

    private static async Task<List<Check>> CompareAsync(IMarketDataProvider provider, FxRatesDay? rates, ReferenceAsset asset, CancellationToken cancellationToken)
    {
        var expected = asset.Expected!;
        var asOf = DateOnly.Parse(asset.AsOf ?? throw new InvalidOperationException("asOf is missing."), CultureInfo.InvariantCulture);
        var history = await provider.GetDailyHistoryAsync(asset.Symbol!, cancellationToken);
        var bars = history.Bars.Where(b => b.Date <= asOf).ToList();
        var series = bars.Select(b => new PricePoint(b.Date, b.Close)).ToList();
        var checks = new List<Check>();

        void Add(string key, string name, decimal ours, decimal tolerance, bool relative = false)
        {
            if (expected.TryGetValue(key, out var reference))
            {
                checks.Add(new Check(name, ours, reference, tolerance, relative));
            }
        }

        // The screens show prices in euros: a price in another currency is converted at the latest ECB rate, as the page's € toggle does.
        var currency = history.Currency ?? "EUR";
        var factor = currency == "EUR" ? 1m : rates is not null && rates.PerEur.TryGetValue(currency, out var perEur) && perEur > 0 ? 1m / perEur : (decimal?)null ?? 1m;
        if (currency != "EUR")
        {
            Console.WriteLine($"  info  quoted in {currency}, compared in EUR at the latest ECB rate (x{Show(factor)})");
        }

        // The live quote carries the price, the previous close, the day and 52-week ranges and the volume the screens show.
        var quotes = await provider.GetQuotesAsync([asset.Symbol!], cancellationToken);
        var quote = quotes.Count > 0 ? quotes[0] : null;
        if (quote is not null)
        {
            Add("price", "price", quote.Price * factor, 0.005m, relative: true);
            Add("previousClose", "previous close", (quote.PreviousClose ?? 0) * factor, 0.005m, relative: true);
            Add("change", "change", (quote.Change ?? 0) * factor, 0.01m, relative: true);
            Add("changePct", "change %", quote.ChangePercent ?? 0, 0.05m);
            Add("dayLow", "day low", (quote.DayLow ?? 0) * factor, 0.01m, relative: true);
            Add("dayHigh", "day high", (quote.DayHigh ?? 0) * factor, 0.01m, relative: true);
            Add("low52", "52w low", (quote.Low52Week ?? 0) * factor, 0.01m, relative: true);
            Add("high52", "52w high", (quote.High52Week ?? 0) * factor, 0.01m, relative: true);
            Add("volume", "volume", quote.Volume ?? 0, 0.1m, relative: true);
        }

        // The window of the 5Y chart: the same calendar date five years back.
        Add("points5y", "5Y chart points", bars.Count(b => b.Date >= asOf.AddYears(-5)), 2m);

        if (RiskMetricsCalculator.Calculate(series) is { } risk)
        {
            Add("yearsOfHistory", "years of data (window)", Math.Min(risk.YearsOfHistory, 10m), 0.5m);
            Add("annualised", "annualised", risk.AnnualisedReturn ?? 0, 0.003m);
            Add("annualised5y", "annualised 5y", risk.AnnualisedReturn5Y ?? 0, 0.003m);
            Add("volatility", "volatility", risk.Volatility ?? 0, 0.005m);
            Add("maxDrawdown", "max drawdown", risk.MaxDrawdown ?? 0, 0.003m);
            Add("bestYear", "best year", risk.BestYear ?? 0, 0m);
            Add("bestYearReturn", "best year return", risk.BestYearReturn ?? 0, 0.003m);
            Add("worstYear", "worst year", risk.WorstYear ?? 0, 0m);
            Add("worstYearReturn", "worst year return", risk.WorstYearReturn ?? 0, 0.003m);
            Add("totalReturn", "total return", risk.TotalReturn ?? 0, 0.01m, relative: true);
            Add("worst12m", "worst 12 months", risk.Worst12Months ?? 0, 0.003m);
            Add("ratio", "return / risk", risk.ReturnRiskRatio ?? 0, 0.03m);
            Add("positiveMonths", "positive months", risk.PositiveMonthsPct ?? 0, 0.02m);
        }

        if (expected.TryGetValue("sim.years", out var simYears) && InvestmentSimulator.Simulate(series, expected["sim.initial"], expected["sim.monthly"], (int)simYears) is { } simulation)
        {
            Add("sim.contributed", "simulator contributed", simulation.Contributed, 0.001m, relative: true);
            Add("sim.monthlyToday", "simulator monthly today", simulation.TodayMonthly, 0.01m, relative: true);
            Add("sim.lumpToday", "simulator lump sum today", simulation.TodayLumpSum, 0.01m, relative: true);
        }

        if (expected.ContainsKey("dividendRate") && await provider.GetDividendStatsAsync(asset.Symbol!, cancellationToken) is { } stats)
        {
            var price = bars.Count > 0 ? bars[^1].Close : 0;
            Add("dividendRate", "dividend rate (source)", stats.AnnualRate ?? 0, 0.02m, relative: true);
            Add("dividendYield", "dividend yield", stats.AnnualRate is > 0 && price > 0 ? stats.AnnualRate.Value / price : 0, 0.002m);
            Add("payout", "payout", stats.PayoutRatio ?? 0, 0.02m);
            var trailing = history.Dividends.Where(d => d.ExDate > asOf.AddYears(-1) && d.ExDate <= asOf).Sum(d => d.Amount);
            Console.WriteLine($"  info  trailing-12-month dividends {Show(trailing)} (the sum of events), against the source's rate {Show(stats.AnnualRate ?? 0)}");
        }

        return checks;
    }

    private static string Show(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}

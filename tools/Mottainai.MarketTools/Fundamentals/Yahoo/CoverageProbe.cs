using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.Web.Application.Market;

namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>
/// INV-4 step 0, part "coverage": a stratified, seeded sample of the catalogue's stocks per home market. First the cheap pass (OpenFIGI home listing, then batched v7 quotes: market cap and
/// currencies), then the fundamentals of the stocks at or above the ranking's market-cap threshold (the population INV-6 can rank), plus a small control group below it, so that a
/// market is never judged on micro-caps the ranking would not see. Everything is cached: a run that stops can be repeated.
/// </summary>
internal static class CoverageProbe
{
    private const decimal ThresholdEur = 300_000_000m;
    // Markets the official bulk sources are meant to carry (US: SEC; the rest of Europe: filings.xbrl.org). Yahoo is only a cross-check there, so a smaller sample is enough.
    private static readonly string[] BulkCovered = ["NYSE", "Nasdaq", "France", "Spain", "UK", "Netherlands", "Italy", "Nordics", "OtherEurope"];
    private static readonly string[] MinorUnits = ["GBp", "GBX", "ZAc", "ILA"];

    public static async Task<int> RunAsync(string[] args, IServiceProvider services, CancellationToken cancellationToken)
    {
        var perMarket = int.Parse(Commands.Option(args, "--per-market") ?? "40", CultureInfo.InvariantCulture);
        var small = int.Parse(Commands.Option(args, "--small") ?? "8", CultureInfo.InvariantCulture);
        var covered = int.Parse(Commands.Option(args, "--covered") ?? "15", CultureInfo.InvariantCulture);
        var draw = int.Parse(Commands.Option(args, "--draw") ?? "70", CultureInfo.InvariantCulture);
        var rpm = double.Parse(Commands.Option(args, "--rpm") ?? "20", CultureInfo.InvariantCulture);

        var catalogue = await StockCatalogue.LoadAsync(services, cancellationToken);
        PrintCatalogue(catalogue);
        var labelled = LabelFile.Read().Select(l => l.Isin).ToHashSet(StringComparer.Ordinal);
        var sample = Drawn(catalogue, draw);
        Console.WriteLine($"\n== Sample: up to {draw} stocks per market drawn with a fixed seed ({sample.Count} in all); the fundamentals are then fetched for the first {perMarket} (the markets the bulk sources carry: {covered}) at or above {ThresholdEur / 1_000_000:0} M EUR plus up to {small} below (control)");

        var figi = new FigiCache();
        await figi.ResolveAsync(services, sample.Select(s => s.Isin), cancellationToken);
        var results = sample.Select(row => Initial(row, figi)).ToList();

        using var yahoo = new YahooClient(rpm);
        var latest = await services.GetRequiredService<IFxRateSource>().GetLatestAsync(cancellationToken);
        var rates = latest.Count > 0 ? latest[0].PerEur : new Dictionary<string, decimal>();
        await QuotePassAsync(yahoo, results, rates, cancellationToken);
        Select(results, perMarket, covered, small);
        StockResult.Write(results);

        await FundamentalsPassAsync(yahoo, results, cancellationToken);
        StockResult.Write(results);
        Print(results, labelled, perMarket);
        Console.WriteLine($"\nYahoo calls made in this run: {yahoo.Requests} (429s: {yahoo.Throttled}{(yahoo.Blocked ? "; STOPPED by throttling, the rest is NOT MEASURED" : string.Empty)})");

        return 0;
    }

    internal static void PrintCatalogue(List<StockRow> catalogue)
    {
        Console.WriteLine($"== Catalogue common stocks: {catalogue.Count:N0} ({catalogue.Count(c => c.InFrankfurt):N0} in the Frankfurt file, {catalogue.Count(c => c.InXetra):N0} in Xetra's)");
        Console.WriteLine($"   home market stated by Frankfurt: {catalogue.Count(c => c.MicOrigin == "Frankfurt"):N0}; guessed from the ISIN prefix: {catalogue.Count(c => c.MicOrigin == "IsinPrefix" && c.Mic is not null):N0}; unknown: {catalogue.Count(c => c.Mic is null):N0}");
        foreach (var g in catalogue.GroupBy(c => c.Group).OrderByDescending(g => g.Count()))
        {
            Console.WriteLine($"   {g.Key,-12} {g.Count(),6:N0}");
        }
    }

    internal static List<StockRow> Drawn(List<StockRow> catalogue, int draw)
    {
        var sample = new List<StockRow>();
        foreach (var group in HomeMics.Groups)
        {
            var rows = catalogue.Where(c => c.Group == group).ToList();
            sample.AddRange(group == "Other" ? Sampling.Stratified(rows, draw, r => r.Mic ?? "(none)", r => r.Isin) : Sampling.Draw(rows, draw, r => r.Isin));
        }

        return sample;
    }

    private static StockResult Initial(StockRow row, FigiCache figi)
    {
        var (symbol, securityType, why) = figi.HomeListing(row);

        return new StockResult
        {
            Isin = row.Isin, Name = row.Name, Group = row.Group, Mic = row.Mic, MicOrigin = row.MicOrigin, InFrankfurt = row.InFrankfurt, InXetra = row.InXetra,
            Symbol = symbol, SecurityType = securityType, Status = why == "ok" ? "not-measured" : why,
        };
    }

    private static async Task QuotePassAsync(YahooClient yahoo, List<StockResult> results, IReadOnlyDictionary<string, decimal> rates, CancellationToken cancellationToken)
    {
        var withSymbol = results.Where(r => r.Symbol is not null).ToList();
        Console.WriteLine($"v7 quotes (50 symbols a call): {withSymbol.Count} symbols, {(withSymbol.Count + 49) / 50} calls");
        foreach (var chunk in withSymbol.Chunk(50))
        {
            var symbols = chunk.Select(r => r.Symbol!).ToList();
            var name = "v7/" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(',', symbols))))[..16] + ".json";
            var reply = await yahoo.QuoteAsync(symbols, name, cancellationToken);
            if (!reply.Ok)
            {
                continue;
            }

            var quotes = YahooParsing.Quotes(reply.Body!).ToDictionary(q => q.Symbol, StringComparer.OrdinalIgnoreCase);
            foreach (var result in chunk)
            {
                if (!quotes.TryGetValue(result.Symbol!, out var quote))
                {
                    result.Status = "no-quote";
                    continue;
                }

                result.Status = "ok";
                result.QuoteType = quote.QuoteType;
                result.QuoteCurrency = quote.Currency;
                result.FinancialCurrency = quote.FinancialCurrency;
                result.MarketCapEur = ToEur(quote, rates);
            }
        }

        Console.WriteLine($"  quotes found {results.Count(r => r.Status == "ok")}, no quote {results.Count(r => r.Status == "no-quote")}, not measured {results.Count(r => r.Symbol is not null && r.Status == "not-measured")}; market cap unknown for {results.Count(r => r.Status == "ok" && r.MarketCapEur is null)}");
    }

    /// <summary>The market cap in euros with the ECB rate of the quote currency. A pence or cent currency is checked against price x shares, because Yahoo is not consistent about the unit.</summary>
    private static decimal? ToEur(QuoteInfo quote, IReadOnlyDictionary<string, decimal> rates)
    {
        if (quote.MarketCap is not { } cap || quote.Currency is not { } currency)
        {
            return null;
        }

        var major = currency;
        if (MinorUnits.Contains(currency, StringComparer.Ordinal))
        {
            major = currency switch { "GBp" or "GBX" => "GBP", "ZAc" => "ZAR", _ => "ILS" };
            if (quote.Price is { } price && quote.Shares is { } shares && price * shares > 0)
            {
                var ratio = cap / (price * shares);
                if (ratio is > 0.5m and < 2m)
                {
                    cap /= 100m;
                }
            }
        }

        if (major == "EUR")
        {
            return cap;
        }

        return rates.TryGetValue(major, out var rate) && rate > 0 ? cap / rate : null;
    }

    private static void Select(List<StockResult> results, int perMarket, int covered, int small)
    {
        foreach (var group in results.GroupBy(r => r.Group))
        {
            var quoted = group.Where(r => r.Status == "ok").ToList();
            var large = quoted.Where(r => r.MarketCapEur >= ThresholdEur).Take(BulkCovered.Contains(group.Key) ? covered : perMarket).ToList();
            var control = quoted.Where(r => r.MarketCapEur is null or < ThresholdEur).Take(small).ToList();
            large.ForEach(r => r.Cohort = "large");
            control.ForEach(r => r.Cohort = "small");
        }
    }

    private static async Task FundamentalsPassAsync(YahooClient yahoo, List<StockResult> results, CancellationToken cancellationToken)
    {
        var todo = results.Where(r => r.Cohort != string.Empty).ToList();
        Console.WriteLine($"fundamentals time series: {todo.Count} stocks ({todo.Count(r => r.Cohort == "large")} at or above the threshold) and quoteSummary assetProfile for the large ones; {todo.Count + todo.Count(r => r.Cohort == "large")} calls at most (cached ones are free)");
        var done = 0;
        foreach (var result in todo)
        {
            var series = await yahoo.TimeseriesAsync(result.Symbol!, "annual", YahooFigure.AnnualTypes(YahooFigure.All), false, null, cancellationToken);
            if (series.Ok)
            {
                var parsed = YahooParsing.Series(series.Body!, "annual");
                result.SeriesFetched = parsed.ErrorCode is null;
                result.Years = YahooFigure.All.ToDictionary(f => f.Name, f => parsed.Years(f.Name));
                result.SeriesCurrency = parsed.Currency;
                result.LatestPeriodEnd = parsed.Values.Values.SelectMany(v => v.Keys).DefaultIfEmpty().Max() is { } d && d != default ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
            }
            else if (series.Status == 404)
            {
                result.SeriesFetched = true;
            }

            if (result.Cohort == "large")
            {
                var summary = await yahoo.SummaryAsync(result.Symbol!, "assetProfile", true, null, cancellationToken);
                if (summary.Ok && YahooParsing.Summary(summary.Body!) is { } info)
                {
                    result.SummaryFetched = true;
                    result.Sector = info.Sector;
                    result.Industry = info.Industry;
                }
                else if (summary.Status is 404 or 401)
                {
                    result.SummaryFetched = true;
                }
            }

            if (++done % 50 == 0)
            {
                Console.WriteLine($"  {done}/{todo.Count} (Yahoo calls {yahoo.Requests})");
                StockResult.Write(results);
            }

            if (yahoo.Blocked)
            {
                break;
            }
        }
    }

    private static string Pct(int count, int of) => of == 0 ? "   n/a" : $"{100.0 * count / of,5:0}%";

    private static void Print(List<StockResult> results, HashSet<string> labelled, int perMarket)
    {
        Console.WriteLine($"\n== Coverage per home market. 'large' = market cap at or above {ThresholdEur / 1_000_000:0} M EUR (the gate population); core-7 = revenue, operating income, operating cash flow, capex, total assets, net income, diluted shares, each with 4+ annual years");
        Console.WriteLine($"{"market",-12} {"drawn",5} {"symbol",6} {"quote",6} | {"large",5} {"core7",6} {"GATE",5} | {"sector",6} {"indus.",6} {"ccy≠",5} | all-fetched core7 | not measured");
        foreach (var group in HomeMics.Groups)
        {
            var rows = results.Where(r => r.Group == group).ToList();
            if (rows.Count == 0)
            {
                continue;
            }

            var large = rows.Where(r => r.Cohort == "large").ToList();
            var fetched = rows.Where(r => r.Cohort != string.Empty).ToList();
            var largeFetched = large.Where(r => r.SeriesFetched).ToList();
            var pass = largeFetched.Count(r => r.Core7With(4));
            var gate = largeFetched.Count == 0 ? "n/a" : 100.0 * pass / largeFetched.Count >= 70 ? "pass" : "FAIL";
            var summarised = large.Where(r => r.SummaryFetched).ToList();
            var differs = large.Where(r => r.FinancialCurrency is not null && r.QuoteCurrency is not null).Count(r => !string.Equals(Major(r.FinancialCurrency!), Major(r.QuoteCurrency!), StringComparison.OrdinalIgnoreCase));
            var allFetched = fetched.Where(r => r.SeriesFetched).ToList();
            Console.WriteLine($"{group,-12} {rows.Count,5} {Pct(rows.Count(r => r.Symbol is not null), rows.Count)} {Pct(rows.Count(r => r.Status == "ok"), rows.Count)} | {large.Count,5} {Pct(pass, largeFetched.Count)} {gate,5} | {Pct(summarised.Count(r => r.Sector is not null), summarised.Count)} {Pct(summarised.Count(r => r.Industry is not null), summarised.Count)} {Pct(differs, large.Count)} | {Pct(allFetched.Count(r => r.Core7With(4)), allFetched.Count)} of {allFetched.Count,3} | {rows.Count(r => r.Cohort != string.Empty && !r.SeriesFetched)}");
        }

        Console.WriteLine("\n== Each figure with 4+ years, large cohort, all markets together (and the share with 5+ years of revenue)");
        var all = results.Where(r => r.Cohort == "large" && r.SeriesFetched).ToList();
        foreach (var figure in YahooFigure.All)
        {
            Console.WriteLine($"   {figure.Name,-26} {Pct(all.Count(r => r.Years.GetValueOrDefault(figure.Name) >= 4), all.Count)}{(figure.Name == "revenue" ? $"   (5+ years: {Pct(all.Count(r => r.Years.GetValueOrDefault("revenue") >= 5), all.Count)})" : string.Empty)}");
        }

        Console.WriteLine("\n== Why the sample thins out, per market (symbol not found: reason counts)");
        foreach (var group in HomeMics.Groups)
        {
            var rows = results.Where(r => r.Group == group && r.Status != "ok").GroupBy(r => r.Status).Select(g => $"{g.Key} {g.Count()}");
            Console.WriteLine($"   {group,-12} {string.Join(", ", rows)}");
        }

        Console.WriteLine("\n== OpenFIGI security type of the home listing (large + small cohorts) and Yahoo quote type");
        foreach (var g in results.Where(r => r.Cohort != string.Empty).GroupBy(r => (r.SecurityType ?? "(none)") + " / " + (r.QuoteType ?? "(none)")).OrderByDescending(g => g.Count()))
        {
            Console.WriteLine($"   {g.Key,-40} {g.Count()}");
        }

        Console.WriteLine($"\nShell companies (Yahoo industry 'Shell Companies') among large with a profile: {results.Count(r => r.Cohort == "large" && r.Industry == "Shell Companies")}");
        Console.WriteLine($"Latest accounts older than 18 months among fetched large: {all.Count(r => r.LatestPeriodEnd is { } d && DateOnly.Parse(d, CultureInfo.InvariantCulture) < DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(-18))}/{all.Count}");
        Console.WriteLine($"Labelled companies in the sample (left out of the industry map, used to measure it): {results.Count(r => labelled.Contains(r.Isin))}");
    }

    private static string Major(string currency) => currency switch { "GBp" or "GBX" => "GBP", "ZAc" => "ZAR", "ILA" => "ILS", _ => currency };
}

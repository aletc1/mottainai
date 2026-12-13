using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Infrastructure.Market;

namespace Mottainai.MarketTools;

/// <summary>
/// Step 0, coverage: for a sample of each asset type, does a source answer — a Yahoo symbol, a quote, a year of daily history, a profile, a Wikipedia description?
/// The sample is the local reference list (<c>.market-data/reference.json</c>, never committed) or an even spread through the Xetra universe by instrument type. The Xetra spread is NOT
/// ordered by popularity, so its rates are a floor for the popular instruments; the 200 most popular per type need Trade Republic's order (or a proxy chosen by a person).
/// </summary>
internal static class CoverageRun
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly string[] XetraStockTypes = ["CS"];
    private static readonly string[] XetraEtpTypes = ["ETF", "ETC", "ETN"];

    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        await using var services = ToolHost.BuildServices(args);
        var options = services.GetRequiredService<IOptions<MarketOptions>>().Value;
        var size = int.TryParse(Commands.Option(args, "--size"), out var s) ? s : 30;
        var types = (Commands.Option(args, "--types") ?? "stock,etp").Split(',', StringSplitOptions.RemoveEmptyEntries);
        var useReference = args.Contains("--reference");

        Console.WriteLine($"keys: finnhub={Configured(options.Finnhub.ApiKey)} fmp={Configured(options.Fmp.ApiKey)} openfigi={Configured(options.OpenFigi.ApiKey)} (profile coverage is 'not measured' without a Finnhub or FMP key)");

        var xetra = await XetraProbe.LoadAsync(null, cancellationToken);
        var sample = new List<SampleAsset>();
        if (useReference)
        {
            sample.AddRange(ReadReference());
        }

        if (types.Contains("stock"))
        {
            sample.AddRange(Spread(xetra, XetraStockTypes, size, "stock"));
        }

        if (types.Contains("etp"))
        {
            sample.AddRange(Spread(xetra, XetraEtpTypes, size, "etp"));
        }

        Console.WriteLine($"sample: {sample.Count} instruments ({string.Join(", ", sample.GroupBy(a => a.Class).Select(g => $"{g.Key}={g.Count()}"))})");
        var rows = sample.Select(a => new CoverageRow(a)).ToList();

        // Each source has its own pace and its own failures: they run side by side, so one source answering 429 never holds up another.
        // --only yahoo,profile,wikipedia runs just those lanes (a throttled source does not have to be asked again to measure another).
        var only = (Commands.Option(args, "--only") ?? "yahoo,profile,wikipedia").Split(',');
        await Task.WhenAll(
            only.Contains("yahoo") ? YahooAsync(services, rows, xetra, cancellationToken) : Task.CompletedTask,
            only.Contains("profile") ? ProfilesAsync(services, rows, options, cancellationToken) : Task.CompletedTask,
            only.Contains("wikipedia") ? WikipediaAsync(services, rows, cancellationToken) : Task.CompletedTask);

        Report(rows, useReference);
        await File.WriteAllTextAsync(
            Path.Combine(ToolHost.DataFolder(), $"coverage-{DateTime.UtcNow:yyyyMMdd-HHmm}.json"),
            JsonSerializer.Serialize(rows.Select(r => new { r.Asset, r.Symbol, r.HasQuote, r.HasHistory1Y, r.HasProfile, r.HasDescription, r.DisplayTicker, r.Errors })),
            cancellationToken);

        return 0;
    }

    private static string Configured(string? key) => string.IsNullOrWhiteSpace(key) ? "no" : "yes";

    private static List<SampleAsset> ReadReference()
    {
        var path = Path.Combine(ToolHost.DataFolder(), "reference.json");
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Create .market-data/reference.json (git-ignored): a list of {isin, name, class, symbol?, wikidataId?, ticker?}.", path);
        }

        return JsonSerializer.Deserialize<List<SampleAsset>>(File.ReadAllText(path), Json) ?? [];
    }

    private static IEnumerable<SampleAsset> Spread(IReadOnlyList<XetraInstrument> xetra, string[] types, int size, string @class)
    {
        var pool = xetra.Where(i => i.InstrumentType is { } t && types.Contains(t)).DistinctBy(i => i.Isin).OrderBy(i => i.Isin, StringComparer.Ordinal).ToList();
        var step = Math.Max(1, pool.Count / Math.Max(1, size));

        return pool.Where((_, index) => index % step == 0).Take(size).Select(i => new SampleAsset(i.Isin, i.Name, @class));
    }

    // OpenFIGI gives the symbols that Yahoo then prices, so those two go one after the other (inside their own lane).
    private static async Task YahooAsync(IServiceProvider services, List<CoverageRow> rows, IReadOnlyList<XetraInstrument> xetra, CancellationToken cancellationToken)
    {
        await ResolveSymbolsAsync(services, rows, xetra, cancellationToken);
        await CheckQuotesAsync(services, rows, cancellationToken);
        await CheckHistoryAsync(services, rows, cancellationToken);
    }

    private static async Task ResolveSymbolsAsync(IServiceProvider services, List<CoverageRow> rows, IReadOnlyList<XetraInstrument> xetra, CancellationToken cancellationToken)
    {
        var resolver = services.GetRequiredService<ISymbolResolver>();
        var mnemonics = xetra.GroupBy(i => i.Isin).ToDictionary(g => g.Key, g => g.First().Mnemonic);
        var needing = rows.Where(r => r.Asset.Symbol is null && r.Asset.Class is "stock" or "etp").ToList();
        Console.WriteLine($"resolving {needing.Count} ISINs with OpenFIGI…");
        try
        {
            var listings = await resolver.ResolveIsinsAsync([.. needing.Select(r => r.Asset.Isin)], cancellationToken);
            for (var i = 0; i < needing.Count; i++)
            {
                var pick = YahooSymbolMapper.Pick(listings[i], needing[i].Asset.Isin);
                needing[i].Symbol = pick is null ? null : YahooSymbolMapper.ToYahoo(pick.Ticker, pick.ExchCode);

                // The ticker rule of the explorer: the Xetra mnemonic for European instruments, the US ticker for US stocks.
                var us = listings[i].FirstOrDefault(l => l.ExchCode is "US" or "UN" or "UW" or "UQ");
                needing[i].DisplayTicker = needing[i].Asset.Isin.StartsWith("US", StringComparison.Ordinal) ? us?.Ticker : mnemonics.GetValueOrDefault(needing[i].Asset.Isin);
            }
        }
        catch (MarketSourceException ex)
        {
            Console.WriteLine($"  openfigi failed: {ex.Code}");
        }

        foreach (var row in rows.Where(r => r.Asset.Symbol is not null))
        {
            row.Symbol = row.Asset.Symbol;
            row.DisplayTicker = row.Asset.Ticker;
        }
    }

    private static async Task CheckQuotesAsync(IServiceProvider services, List<CoverageRow> rows, CancellationToken cancellationToken)
    {
        var provider = services.GetRequiredService<IMarketDataProvider>();
        var symbols = rows.Where(r => r.Symbol is not null).Select(r => r.Symbol!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        Console.WriteLine($"quotes for {symbols.Count} symbols…");
        try
        {
            var quotes = (await provider.GetQuotesAsync(symbols, cancellationToken)).Select(q => q.Symbol).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows.Where(r => r.Symbol is not null))
            {
                row.HasQuote = quotes.Contains(row.Symbol!);
            }
        }
        catch (MarketSourceException ex)
        {
            Console.WriteLine($"  quotes failed: {ex.Code}");
            foreach (var row in rows)
            {
                row.AddError($"quote:{ex.Code}");
            }
        }
    }

    private static async Task CheckHistoryAsync(IServiceProvider services, List<CoverageRow> rows, CancellationToken cancellationToken)
    {
        var provider = services.GetRequiredService<IMarketDataProvider>();
        var todo = rows.Where(r => r.Symbol is not null).ToList();
        Console.WriteLine($"daily history for {todo.Count} symbols (paced)…");
        var consecutiveFailures = 0;
        foreach (var row in todo)
        {
            try
            {
                var history = await provider.GetDailyHistoryAsync(row.Symbol!, cancellationToken);
                row.Bars = history.Bars.Count;
                row.HasHistory1Y = history.Bars.Count >= 240 && history.Bars[^1].Date.DayNumber - history.Bars[0].Date.DayNumber >= 360;
                consecutiveFailures = 0;
            }
            catch (MarketSourceException ex)
            {
                row.AddError($"history:{ex.Code}");
                row.HasHistory1Y = ex.Code == "not-found" ? false : null; // refused is not "no"
                consecutiveFailures = ex.Code == "not-found" ? 0 : consecutiveFailures + 1;
                if (consecutiveFailures >= 10)
                {
                    Console.WriteLine($"  stopping the history check: 10 failures in a row ({ex.Code}). The rest is not measured.");
                    break;
                }
            }
        }
    }

    private static async Task ProfilesAsync(IServiceProvider services, List<CoverageRow> rows, MarketOptions options, CancellationToken cancellationToken)
    {
        var profiles = services.GetServices<ICompanyProfileSource>().ToList();
        var finnhub = !string.IsNullOrWhiteSpace(options.Finnhub.ApiKey);
        var fmp = !string.IsNullOrWhiteSpace(options.Fmp.ApiKey);
        if (!finnhub && !fmp)
        {
            return;
        }

        foreach (var row in rows.Where(r => r.Asset.Class == "stock"))
        {
            foreach (var source in profiles.Where(p => p.Source == MarketSources.Finnhub ? finnhub : fmp))
            {
                try
                {
                    if (await source.GetProfileAsync(row.Asset.Isin, row.Symbol?.Split('.')[0], cancellationToken) is { Sector: not null } or { Industry: not null })
                    {
                        row.HasProfile = true;
                        break;
                    }

                    row.HasProfile ??= false;
                }
                catch (MarketSourceException ex)
                {
                    row.AddError($"{source.Source}:{ex.Code}");
                }
            }
        }
    }

    private static async Task WikipediaAsync(IServiceProvider services, List<CoverageRow> rows, CancellationToken cancellationToken)
    {
        var wikipedia = services.GetRequiredService<IAssetDescriptionSource>();
        var consecutiveFailures = 0;
        foreach (var row in rows)
        {
            try
            {
                row.HasDescription = await wikipedia.GetAsync(row.Asset.Isin, row.Asset.WikidataId, cancellationToken) is not null;
                consecutiveFailures = 0;
            }
            catch (MarketSourceException ex)
            {
                row.AddError($"wikipedia:{ex.Code}");
                if (++consecutiveFailures >= 8)
                {
                    Console.WriteLine($"  stopping the Wikipedia check: 8 failures in a row ({ex.Code}). The rest is not measured.");
                    break;
                }
            }
        }
    }

    private static void Report(List<CoverageRow> rows, bool reference)
    {
        Console.WriteLine();
        Console.WriteLine("type       n    symbol  quote  history>=1y(measured)  profile(measured)  wikipedia(measured)  quote+history(of n)  rule(>=90%)");
        foreach (var group in rows.GroupBy(r => r.Asset.Class))
        {
            var n = group.Count();
            string Pct(int count, int of) => of == 0 ? "n/a" : $"{100.0 * count / of:0}%";
            var measured = group.Where(r => r.HasProfile is not null).ToList();
            var both = group.Count(r => r.HasQuote && r.HasHistory1Y == true);
            var historyMeasured = group.Count(r => r.HasHistory1Y is not null);
            var wikiMeasured = group.Count(r => r.HasDescription is not null);
            Console.WriteLine($"{group.Key,-9} {n,4}  {Pct(group.Count(r => r.Symbol is not null), n),6}  {Pct(group.Count(r => r.HasQuote), n),5}  {Pct(group.Count(r => r.HasHistory1Y == true), historyMeasured),7}({historyMeasured,3})  {Pct(measured.Count(r => r.HasProfile == true), measured.Count),8}({measured.Count,3})     {Pct(group.Count(r => r.HasDescription == true), wikiMeasured),6}({wikiMeasured,3})      {Pct(both, n),8}      {(n > 0 && 100.0 * both / n >= 90 ? "yes" : "NO")}");
        }

        Console.WriteLine();
        Console.WriteLine("errors by code: " + (string.Join(", ", rows.SelectMany(r => r.Errors).GroupBy(e => e).OrderByDescending(g => g.Count()).Select(g => $"{g.Key}x{g.Count()}")) is { Length: > 0 } e ? e : "none"));

        if (reference)
        {
            Console.WriteLine();
            Console.WriteLine("reference assets (flags only):");
            foreach (var row in rows.Where(r => r.Asset.Ticker is not null || r.Asset.Symbol is not null))
            {
                Console.WriteLine($"  {row.Asset.Isin,-13} {row.Asset.Class,-9} symbol={(row.Symbol is null ? "NO" : "yes")} quote={Flag(row.HasQuote)} history1y={Flag(row.HasHistory1Y)}({row.Bars} bars) wikipedia={Flag(row.HasDescription)} ticker-rule={(row.DisplayTicker is null ? "n/a" : row.DisplayTicker == row.Asset.Ticker ? "match" : "MISMATCH")}");
            }
        }
    }

    private static string Flag(bool? value) => value is null ? "not measured" : value.Value ? "yes" : "NO";
}

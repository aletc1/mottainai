using System.Globalization;

namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>
/// INV-4 step 0, part "taxonomy". <c>--collect</c> lists the Yahoo sector and industry labels seen on the coverage sample <b>without the 50 labelled companies</b> (counts only), which is what
/// <c>yahoo-industry-map.json</c> is written from, so the map is not tuned on its own test. Without it, the map is measured on the 50 hand labels and put next to the INV-3 figures.
/// </summary>
internal static class YahooTaxonomyProbe
{
    public static async Task<int> RunAsync(string[] args, IServiceProvider services, CancellationToken cancellationToken)
    {
        var labels = LabelFile.Read();
        if (labels.Count == 0)
        {
            Console.Error.WriteLine("No labels.json: run 'probe-fundamentals labels' first.");

            return 2;
        }

        var results = StockResult.Read();
        if (args.Contains("--collect"))
        {
            Collect(results, labels);

            return 0;
        }

        var taxonomy = Drafts.Read<Taxonomy>("taxonomy.json");
        YahooIndustryMap map;
        try
        {
            map = YahooIndustryMap.Load();
        }
        catch (FileNotFoundException)
        {
            Console.Error.WriteLine("No yahoo-industry-map.json next to the classification code: run with --collect, write the map from that list, then run again.");

            return 2;
        }

        using var yahoo = new YahooClient(double.Parse(Commands.Option(args, "--rpm") ?? "20", CultureInfo.InvariantCulture));
        var figi = new FigiCache();
        await figi.ResolveAsync(services, labels.Select(l => l.Isin), cancellationToken);
        var answers = new Dictionary<string, (string? Sector, string? Industry, string? YahooSector, string? YahooIndustry)>();
        var notMeasured = 0;
        foreach (var label in labels)
        {
            var mic = HomeMics.MicFromIsin(label.Isin);
            var (symbol, _, _) = figi.HomeListing(new StockRow(label.Isin, label.Name, mic, "IsinPrefix", false, false));
            if (symbol is null)
            {
                continue;
            }

            var reply = await yahoo.SummaryAsync(symbol, "assetProfile", true, null, cancellationToken);
            if (reply.NotMeasured)
            {
                notMeasured++;
            }
            else if (reply.Ok && YahooParsing.Summary(reply.Body!) is { } info)
            {
                var (sector, industry) = map.Map(info.Sector, info.Industry, taxonomy);
                answers[label.Isin] = (sector, industry, info.Sector, info.Industry);
            }
        }

        Console.WriteLine($"== Yahoo industry map v{map.Version} on {labels.Count} hand-labelled companies ({labels.Count(l => l.Region == "US")} US, {labels.Count(l => l.Region == "EU")} European); not measured (throttled): {notMeasured}");
        Console.WriteLine($"{"region",-6} {"answered",9} {"sector right (of all)",22} {"industry right (of all)",24} {"industry right (of those giving one)",38}");
        foreach (var region in new[] { "ALL", "US", "EU" })
        {
            var subset = labels.Where(l => region == "ALL" || l.Region == region).ToList();
            var got = subset.Where(l => answers.TryGetValue(l.Isin, out var a) && a.Sector is not null).ToList();
            var withIndustry = got.Where(l => answers[l.Isin].Industry is not null).ToList();
            Console.WriteLine($"{region,-6} {Pct(got.Count, subset.Count),9} {Pct(got.Count(l => answers[l.Isin].Sector == l.Sector), subset.Count),22} {Pct(withIndustry.Count(l => answers[l.Isin].Industry == l.Industry), subset.Count),24} {Pct(withIndustry.Count(l => answers[l.Isin].Industry == l.Industry), withIndustry.Count),38}");
        }

        Console.WriteLine("INV-3 for comparison (n = 50): SIC sector 84 % / industry 80 % (US only, n = 25); Wikidata 74 % / 42 %; chain SIC > Finnhub > Wikidata 82 % / 60 %.");
        Console.WriteLine("wrong at sector level: " + string.Join("; ", labels.Where(l => answers.TryGetValue(l.Isin, out var a) && a.Sector != l.Sector).Select(l => $"{l.Name}: {answers[l.Isin].Sector ?? "unmapped"} ({answers[l.Isin].YahooSector}/{answers[l.Isin].YahooIndustry}) vs {l.Sector}")));
        Console.WriteLine("Yahoo labels the map does not know: " + string.Join("; ", answers.Values.Where(a => a.Industry is null && a.YahooIndustry is not null).Select(a => $"{a.YahooSector}/{a.YahooIndustry}").Distinct()));

        // The SIC question: does Yahoo's profile miss US companies?
        var us = results.Where(r => r.Cohort == "large" && r.Group is "NYSE" or "Nasdaq").ToList();
        var summarised = us.Where(r => r.SummaryFetched).ToList();
        Console.WriteLine($"\nUS companies of the large cohort with a Yahoo profile: sector {Pct(summarised.Count(r => r.Sector is not null), summarised.Count)}, industry {Pct(summarised.Count(r => r.Industry is not null), summarised.Count)} (n = {summarised.Count}): this decides whether SIC has to come into INV-4.");

        return 0;
    }

    private static void Collect(List<StockResult> results, List<LabelledCompany> labels)
    {
        var excluded = labels.Select(l => l.Isin).ToHashSet(StringComparer.Ordinal);
        var rows = results.Where(r => r.Industry is not null && !excluded.Contains(r.Isin)).ToList();
        Console.WriteLine($"== Yahoo labels on the coverage sample without the {excluded.Count} labelled companies: {rows.Count} stocks with a profile");
        foreach (var sector in rows.GroupBy(r => r.Sector ?? "(none)").OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            Console.WriteLine($"[{sector.Key}] {sector.Count()}");
            foreach (var industry in sector.GroupBy(r => r.Industry!).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal))
            {
                Console.WriteLine($"    {industry.Key} x{industry.Count()}");
            }
        }
    }

    private static string Pct(int count, int of) => of == 0 ? "n/a" : $"{100.0 * count / of:0}%";
}

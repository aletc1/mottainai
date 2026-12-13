using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Infrastructure.Market;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// Q11. How often does each classification source (SIC, Finnhub's industry label, Wikidata's industry P452) and the chain SIC -> Finnhub -> Wikidata land on the right sector and industry
/// of the draft taxonomy, on 50 companies labelled by hand (25 US, 25 European; <c>.market-data/labels.json</c>)? A source that cannot be reached is "not measured", never "wrong".
/// <c>--collect-wikidata</c> lists the P452 labels of the explorer's stocks (the 50 excluded), which is what the Wikidata map is written from, so that the map is not tuned on the test set.
/// </summary>
internal static class TaxonomyProbe
{
    private sealed record Answer(string? Sector, string? Industry);

    public static async Task<int> RunAsync(string[] args, IServiceProvider services, CancellationToken cancellationToken)
    {
        var refresh = args.Contains("--refresh");
        var labelsPath = Path.Combine(ToolHost.DataFolder(), "labels.json");
        if (!File.Exists(labelsPath))
        {
            Console.Error.WriteLine($"No {labelsPath}: it is the 50 hand labels (git-ignored).");

            return 2;
        }

        var labels = JsonSerializer.Deserialize<List<LabelledCompany>>(File.ReadAllText(labelsPath), Drafts.Json) ?? [];
        using var wiki = new SourceClient("wikidata", "Mottainai-market/1.0 (private family finance app)", 1);
        if (args.Contains("--collect-wikidata"))
        {
            return await CollectAsync(services, wiki, labels, refresh, cancellationToken);
        }

        var taxonomy = Drafts.Read<Taxonomy>("taxonomy.json");
        var sicMap = SicMap.Load();
        var finnhubMap = FinnhubIndustryMap.Load();
        var wikidataMap = WikidataIndustryMap.Load();
        Console.WriteLine($"== Q11 taxonomy accuracy. Sample: {labels.Count} companies labelled by hand ({labels.Count(l => l.Region == "US")} US, {labels.Count(l => l.Region == "EU")} European), chosen as well-known names across the 11 sectors; labelled from their own public descriptions, written before the sources were looked at.");
        Console.WriteLine($"taxonomy: {taxonomy.Sectors.Count} sectors, {taxonomy.Industries.Count} industries; wikidata map entries: {wikidataMap.Entries.Count}");

        var sic = SicAnswers(labels, sicMap, taxonomy);
        var finnhub = await FinnhubAnswersAsync(services, labels, finnhubMap, cancellationToken);
        var wikidata = await WikidataAnswersAsync(wiki, labels, wikidataMap, refresh, cancellationToken);
        var chain = labels.Select(l => (l.Isin, Answer: First(sic?.GetValueOrDefault(l.Isin), finnhub?.GetValueOrDefault(l.Isin), wikidata?.GetValueOrDefault(l.Isin)))).Where(x => x.Answer is not null).ToDictionary(x => x.Isin, x => x.Answer!);

        Console.WriteLine("\nsource                 answered   sector right (of all)   industry right (of all)   industry right (of those giving one)");
        foreach (var region in new[] { "ALL", "US", "EU" })
        {
            var subset = labels.Where(l => region == "ALL" || l.Region == region).ToList();
            Console.WriteLine($"-- {region} ({subset.Count})");
            Line("SIC", subset, sic, available: region != "EU" && sic is not null);
            Line("Finnhub", subset, finnhub, available: finnhub is not null);
            Line("Wikidata P452", subset, wikidata, available: wikidata is not null);
            Line("chain SIC>Finnhub>Wikidata", subset, chain, available: true);
        }

        Console.WriteLine("\nwrong at sector level (chain): " + string.Join("; ", labels.Where(l => chain.TryGetValue(l.Isin, out var a) && a.Sector != l.Sector).Select(l => $"{l.Name}: {chain[l.Isin].Sector} vs {l.Sector}")));

        return 0;
    }

    private static Answer? First(params Answer?[] answers) => answers.FirstOrDefault(a => a is { Sector: not null });

    private static void Line(string name, List<LabelledCompany> subset, Dictionary<string, Answer>? answers, bool available)
    {
        if (!available || answers is null)
        {
            Console.WriteLine($"{name,-26} NOT MEASURED");

            return;
        }

        var got = subset.Select(l => (Label: l, Answer: answers.GetValueOrDefault(l.Isin))).Where(x => x.Answer is { Sector: not null }).ToList();
        var withIndustry = got.Where(x => x.Answer!.Industry is not null).ToList();
        string Pct(int n, int of) => of == 0 ? "n/a" : $"{100.0 * n / of:0}%";
        Console.WriteLine($"{name,-26} {Pct(got.Count, subset.Count),8}   {Pct(got.Count(x => x.Answer!.Sector == x.Label.Sector), subset.Count),20}   {Pct(withIndustry.Count(x => x.Answer!.Industry == x.Label.Industry), subset.Count),22}   {Pct(withIndustry.Count(x => x.Answer!.Industry == x.Label.Industry), withIndustry.Count),30}");
    }

    private static Dictionary<string, Answer>? SicAnswers(List<LabelledCompany> labels, SicMap sicMap, Taxonomy taxonomy)
    {
        var answers = new Dictionary<string, Answer>();
        if (!File.Exists(SecUniverse.UniversePath()))
        {
            Console.WriteLine("SIC: the SEC universe is not built yet (probe-sec universe): NOT MEASURED");

            return null;
        }

        var universe = JsonSerializer.Deserialize<List<SecCompany>>(File.ReadAllText(SecUniverse.UniversePath())) ?? [];
        foreach (var label in labels.Where(l => l.Region == "US" && l.Ticker is not null))
        {
            var company = universe.FirstOrDefault(c => c.Tickers.Contains(label.Ticker!, StringComparer.OrdinalIgnoreCase));
            if (company?.Sic is { } sic && sicMap.Industry(sic) is { } industry)
            {
                answers[label.Isin] = new Answer(taxonomy.SectorOf(industry), industry);
            }
        }

        return answers;
    }

    private static async Task<Dictionary<string, Answer>?> FinnhubAnswersAsync(IServiceProvider services, List<LabelledCompany> labels, FinnhubIndustryMap map, CancellationToken cancellationToken)
    {
        if (!await FinnhubReachableAsync(services, cancellationToken))
        {
            Console.WriteLine("Finnhub: NOT MEASURED (no key, or finnhub.io did not answer a plain request within 15 s from this network; measure it from another network or from Azure)");

            return null;
        }

        var finnhub = services.GetServices<ICompanyProfileSource>().FirstOrDefault(s => s.Source == MarketSources.Finnhub);
        var answers = new Dictionary<string, Answer>();
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var failures = 0;
        foreach (var label in labels)
        {
            try
            {
                var profile = finnhub is null ? null : await finnhub.GetProfileAsync(label.Isin, label.Ticker, cancellationToken);
                if (profile?.Industry is { } text)
                {
                    seen[text] = seen.GetValueOrDefault(text) + 1;
                    if (map.Labels.FirstOrDefault(m => string.Equals(m.Label, text, StringComparison.OrdinalIgnoreCase)) is { } mapped)
                    {
                        answers[label.Isin] = new Answer(mapped.Sector, mapped.Industry);
                    }
                }

                failures = 0;
            }
            catch (MarketSourceException ex)
            {
                Console.WriteLine($"Finnhub: {ex.Code}");
                if (ex.Code == "not-configured" || ++failures >= 3)
                {
                    Console.WriteLine("Finnhub: unreachable or not configured from here: NOT MEASURED (measure it from another network or from Azure)");

                    return null;
                }
            }
        }

        var unmapped = seen.Where(s => map.Labels.All(m => !string.Equals(m.Label, s.Key, StringComparison.OrdinalIgnoreCase))).ToList();
        Console.WriteLine($"Finnhub: {seen.Values.Sum()} of {labels.Count} had an industry label ({seen.Count} distinct); labels not in the draft map: {(unmapped.Count == 0 ? "none" : string.Join(", ", unmapped.Select(u => $"{u.Key}x{u.Value}")))}");

        return answers;
    }

    /// <summary>The application's client retries and waits for a long time; one plain request with a short timeout says whether Finnhub can be reached from here at all.</summary>
    private static async Task<bool> FinnhubReachableAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var key = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<MarketOptions>>().Value.Finnhub.ApiKey;
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://finnhub.io/api/v1/stock/profile2?symbol=AAPL");
        request.Headers.Add("X-Finnhub-Token", key);
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            Console.WriteLine($"Finnhub reachability: HTTP {(int)response.StatusCode}");

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    private static async Task<Dictionary<string, Answer>?> WikidataAnswersAsync(SourceClient wiki, List<LabelledCompany> labels, WikidataIndustryMap map, bool refresh, CancellationToken cancellationToken)
    {
        var industries = await Wikidata.IndustriesAsync(wiki, [.. labels.Select(l => l.Isin)], refresh, cancellationToken);
        if (industries.Count == 0)
        {
            Console.WriteLine("Wikidata: no answer from the SPARQL endpoint: NOT MEASURED");

            return null;
        }

        var answers = new Dictionary<string, Answer>();
        var found = 0;
        var withIndustry = 0;
        foreach (var label in labels)
        {
            if (!industries.TryGetValue(label.Isin, out var list))
            {
                continue;
            }

            found++;
            if (list.Count > 0)
            {
                withIndustry++;
            }

            var mapped = list.Select(i => map.Entries.FirstOrDefault(e => e.Qid == i.Qid)).FirstOrDefault(e => e is not null);
            if (mapped is not null)
            {
                answers[label.Isin] = new Answer(mapped.Sector, mapped.Industry);
            }
        }

        Console.WriteLine($"Wikidata: ISIN found {found}/{labels.Count}; with an industry (P452) {withIndustry}; mapped by the draft map {answers.Count}");

        return answers;
    }

    private static async Task<int> CollectAsync(IServiceProvider services, SourceClient wiki, List<LabelledCompany> labels, bool refresh, CancellationToken cancellationToken)
    {
        var explorer = await ExplorerUniverse.LoadAsync(services, resolve: false, cancellationToken);
        var excluded = labels.Select(l => l.Isin).ToHashSet(StringComparer.Ordinal);
        var isins = explorer.Select(e => e.Isin).Where(i => !excluded.Contains(i)).ToList();
        Console.WriteLine($"collecting Wikidata industries for {isins.Count} explorer stocks (the {excluded.Count} labelled ones left out)");
        var industries = await Wikidata.IndustriesAsync(wiki, isins, refresh, cancellationToken);
        var counts = industries.Values.SelectMany(v => v.DistinctBy(i => i.Qid)).GroupBy(i => (i.Qid, i.Label)).OrderByDescending(g => g.Count()).ToList();
        Console.WriteLine($"ISINs found in Wikidata: {industries.Count}/{isins.Count}; with at least one P452: {industries.Count(i => i.Value.Count > 0)}; distinct industry items: {counts.Count}");
        var path = Path.Combine(ToolHost.DataFolder(), "fundamentals", "wikidata-p452-labels.json");
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(counts.Select(g => new { g.Key.Qid, g.Key.Label, Count = g.Count() })), cancellationToken);
        foreach (var group in counts.Take(120))
        {
            Console.WriteLine($"  {group.Key.Qid,-10} {group.Count(),4}  {group.Key.Label}");
        }

        return 0;
    }
}

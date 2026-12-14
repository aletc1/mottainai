using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.Web.Application.Market;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary><c>probe-esef members|coverage|concepts</c>: the European half of the spike (questions 6, 7, 9, 13 and the Europe side of 14).</summary>
internal static class EsefProbe
{
    private static readonly (string Label, string Url)[] RegulatorPages =
    [
        ("CNMV robots.txt", "https://www.cnmv.es/robots.txt"),
        ("CNMV home", "https://www.cnmv.es/"),
        ("ESMA ESAP page", "https://www.esma.europa.eu/esmas-activities/data/european-single-access-point-esap"),
        ("Unternehmensregister robots.txt", "https://www.unternehmensregister.de/robots.txt"),
        ("Unternehmensregister home", "https://www.unternehmensregister.de/"),
    ];

    private static readonly string[] ChallengeMarkers = ["incapsula", "_Incapsula_", "captcha", "cf-chl", "Request unsuccessful", "awswaf"];
    private static readonly string[] OperatingNames = ["operat", "ebit", "explotaci", "betrieb", "exploit", "gestion", "trading", "rendimento", "resultatoperat"];

    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        var step = args.Length > 1 ? args[1] : string.Empty;
        if (step is not ("members" or "coverage" or "concepts" or "regulators"))
        {
            Console.Error.WriteLine("usage: probe-esef members|coverage|concepts|regulators [--refresh] [--max 600] [--packages 30] [--missing 50] [--input <xbrl-json fixture dir or file>]");

            return 2;
        }

        if (step == "concepts" && Commands.Option(args, "--input") is { } input)
        {
            return ScanFixtures(input);
        }

        await using var services = ToolHost.BuildServices(args);
        using var client = EsefIndex.Client(args);
        var refresh = args.Contains("--refresh");

        return step switch
        {
            "members" => await IndexMembers.BuildAsync(client, refresh, cancellationToken),
            "regulators" => await RegulatorsAsync(client, cancellationToken),
            "coverage" => await CoverageAsync(args, services, client, refresh, cancellationToken),
            _ => await ConceptsAsync(args, services, client, refresh, cancellationToken),
        };
    }

    public static string? LeiOf(EuSampleItem item, Dictionary<string, GleifProbe.Resolution> resolved) =>
        resolved.TryGetValue(item.Isin, out var r) ? (r.File ?? (string.IsNullOrEmpty(r.Api) ? null : r.Api) ?? r.Wikidata ?? item.WikidataLei) : item.WikidataLei;

    private static (DateOnly From, DateOnly To) Window(int year) => (new DateOnly(year, 6, 30), new DateOnly(year + 1, 6, 29));

    private static async Task<int> CoverageAsync(string[] args, IServiceProvider services, SourceClient client, bool refresh, CancellationToken cancellationToken)
    {
        var filings = await EsefIndex.LoadAsync(client, refresh, cancellationToken);
        var sample = await EuSample.BuildAsync(services, cancellationToken);
        var resolved = GleifProbe.ReadResolved();
        var year = DateTime.UtcNow.Year - 1;
        var (from25, to25) = Window(year);
        var (from24, to24) = Window(year - 1);
        var byLei = filings.Where(f => f.IsLei).ToLookup(f => f.Identifier, StringComparer.Ordinal);
        Console.WriteLine($"== Q6 coverage of filings.xbrl.org. Index: {filings.Count} reports, {filings.Select(f => f.Identifier).Distinct().Count()} entities ({filings.Where(f => f.IsLei).Select(f => f.Identifier).Distinct().Count()} with a LEI), {filings.Select(f => f.Country).Distinct().Count()} countries.");
        Console.WriteLine($"'last fiscal year' = a report whose period ends between {from25:yyyy-MM-dd} and {to25:yyyy-MM-dd} (FY{year}); FY{year - 1} = {from24:yyyy-MM-dd}..{to24:yyyy-MM-dd}. A sample company is matched by LEI (GLEIF file, then GLEIF API, then Wikidata).");
        Console.WriteLine($"Sample (a) explorer: the Xetra common stocks with an EU/EEA/UK/CH ISIN; (b) IBEX 35 and EURO STOXX 50 members from .market-data/index-members.json ({IndexMembers.Read().Count(m => m.Index == "IBEX 35")} and {IndexMembers.Read().Count(m => m.Index == "EURO STOXX 50")} members found). Counts are of ISINs.");

        string Pct(int n, int of) => of == 0 ? "  n/a" : $"{100.0 * n / of,5:0.0}%";
        void Table(string title, List<EuSampleItem> items)
        {
            Console.WriteLine($"\n{title}: {items.Count} ISINs");
            Console.WriteLine("country    n   LEI found   FY{0}    FY{1}    any report", year, year - 1);
            foreach (var group in items.GroupBy(i => i.Country).OrderByDescending(g => g.Count()).Select(g => (Key: g.Key, Items: g.ToList())).Append((Key: "ALL", Items: items)))
            {
                var withLei = group.Items.Where(i => LeiOf(i, resolved) is not null).ToList();
                bool Has(EuSampleItem i, DateOnly from, DateOnly to) => byLei[LeiOf(i, resolved)!].Any(f => f.PeriodEnd >= from && f.PeriodEnd <= to);
                Console.WriteLine($"{group.Key,-6} {group.Items.Count,5}   {Pct(withLei.Count, group.Items.Count)}   {Pct(withLei.Count(i => Has(i, from25, to25)), group.Items.Count)}   {Pct(withLei.Count(i => Has(i, from24, to24)), group.Items.Count)}   {Pct(withLei.Count(i => byLei[LeiOf(i, resolved)!].Any()), group.Items.Count)}");
            }
        }

        Table("(a) explorer European stocks", [.. sample.Where(i => i.Source.StartsWith("explorer", StringComparison.Ordinal))]);
        foreach (var index in new[] { "IBEX 35", "EURO STOXX 50" })
        {
            Table($"(b) {index}", [.. sample.Where(i => i.Source.Contains(index, StringComparison.Ordinal))]);
        }

        PublicationDate(filings, sample, resolved, year);
        await MissingAsync(args, services, filings, sample, resolved, year, cancellationToken);
        await RegulatorsAsync(client, cancellationToken);

        return 0;
    }

    private static void PublicationDate(List<EsefFiling> filings, List<EuSampleItem> sample, Dictionary<string, GleifProbe.Resolution> resolved, int year)
    {
        Console.WriteLine("\n== Q9 publication date and Q14 (Europe) timing");
        var withPublished = filings.Count(f => f.Published is not null);
        Console.WriteLine($"fields per report: period_end (all), date_added ({filings.Count(f => f.DateAdded is not null)}/{filings.Count}), published ({withPublished}/{filings.Count} = {100.0 * withPublished / filings.Count:0.0}%), processed (not kept)");
        var both = filings.Where(f => f.Published is not null && f.DateAdded is not null).ToList();
        if (both.Count > 0)
        {
            var gaps = both.Select(f => (f.DateAdded!.Value - f.Published!.Value).TotalDays).Order().ToList();
            Console.WriteLine($"  where both exist ({both.Count}): date_added minus published, days: p10 {Q(gaps, 0.1):0}, median {Q(gaps, 0.5):0}, p90 {Q(gaps, 0.9):0}; date_added earlier than published in {both.Count(f => f.DateAdded < f.Published)} cases");
        }

        var (from, to) = Window(year);
        var recent = filings.Where(f => f.PeriodEnd >= from && f.PeriodEnd <= to && f.DateAdded is not null && EuSample.Countries.Contains(f.Country)).ToList();
        var lag = recent.Select(f => (f.DateAdded!.Value - f.PeriodEnd.ToDateTime(TimeOnly.MinValue)).TotalDays).Order().ToList();
        Console.WriteLine($"  FY{year} reports of European countries ({recent.Count}): days from period end to date_added: p10 {Q(lag, 0.1):0}, median {Q(lag, 0.5):0}, p90 {Q(lag, 0.9):0}");
        Console.WriteLine($"  by month the report was added (date_added), FY{year} reports: {string.Join(", ", recent.GroupBy(f => f.DateAdded!.Value.ToString("yyyy-MM", CultureInfo.InvariantCulture)).OrderBy(g => g.Key).Select(g => $"{g.Key}={g.Count()}"))}");
        var weeks = filings.Where(f => f.DateAdded is not null && f.DateAdded >= DateTime.UtcNow.AddDays(-364) && EuSample.Countries.Contains(f.Country))
            .GroupBy(f => ISOWeek.GetYear(f.DateAdded!.Value) * 100 + ISOWeek.GetWeekOfYear(f.DateAdded!.Value)).Select(g => g.Count()).Order().ToList();
        Console.WriteLine($"  reports added per week over the last 52 weeks (European countries): median {Q(weeks.Select(w => (double)w).ToList(), 0.5):0}, p90 {Q(weeks.Select(w => (double)w).ToList(), 0.9):0}, max {weeks.DefaultIfEmpty(0).Max()}");
        var leis = sample.Select(i => LeiOf(i, resolved)).Where(l => l is not null).ToHashSet(StringComparer.Ordinal);
        var covered = recent.Where(f => leis.Contains(f.Identifier)).ToList();
        Console.WriteLine($"  of those, reports of sample companies ({covered.Count}): median days to date_added {Q(covered.Select(f => (f.DateAdded!.Value - f.PeriodEnd.ToDateTime(TimeOnly.MinValue)).TotalDays).Order().ToList(), 0.5):0}");
        Console.WriteLine($"  fiscal years in the index per covered company (reports with a period end in the last 5 years): {string.Join(", ", filings.Where(f => leis.Contains(f.Identifier) && f.PeriodEnd >= new DateOnly(year - 4, 1, 1)).GroupBy(f => f.Identifier).GroupBy(g => g.Select(f => f.PeriodEnd.Year).Distinct().Count()).OrderBy(g => g.Key).Select(g => $"{g.Key}y={g.Count()}"))}");
    }

    private static double Q(List<double> sorted, double quantile) => sorted.Count == 0 ? double.NaN : sorted[(int)Math.Min(sorted.Count - 1, Math.Floor(quantile * sorted.Count))];

    private static async Task MissingAsync(string[] args, IServiceProvider services, List<EsefFiling> filings, List<EuSampleItem> sample, Dictionary<string, GleifProbe.Resolution> resolved, int year, CancellationToken cancellationToken)
    {
        var (from, to) = Window(year);
        var known = sample.Select(i => LeiOf(i, resolved)).Where(l => l is not null).ToHashSet(StringComparer.Ordinal);
        var missing = filings.Where(f => f.IsLei && f.PeriodEnd >= from && f.PeriodEnd <= to && EuSample.Countries.Contains(f.Country) && !known.Contains(f.Identifier)).DistinctBy(f => f.Identifier).ToList();
        var inExplorer = filings.Where(f => f.IsLei && f.PeriodEnd >= from && f.PeriodEnd <= to && EuSample.Countries.Contains(f.Country) && known.Contains(f.Identifier)).DistinctBy(f => f.Identifier).Count();
        Console.WriteLine($"\n== Q13 Europe: issuers with a FY{year} report in a European country: {inExplorer + missing.Count}; matched to an explorer/index stock: {inExplorer}; MISSING from the explorer: {missing.Count}");
        Console.WriteLine($"  missing by country: {string.Join(", ", missing.GroupBy(f => f.Country).OrderByDescending(g => g.Count()).Take(12).Select(g => $"{g.Key}={g.Count()}"))}");
        var leiIsinsPath = Path.Combine(ToolHost.DataFolder(), "fundamentals", "gleif-lei-isins.json");
        var leiIsins = File.Exists(leiIsinsPath) ? JsonSerializer.Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(leiIsinsPath)) ?? [] : [];
        var withIsin = missing.Where(f => leiIsins.ContainsKey(f.Identifier)).ToList();
        Console.WriteLine($"  of the missing, with at least one ISIN in the GLEIF file: {withIsin.Count} ({100.0 * withIsin.Count / Math.Max(1, missing.Count):0.0}%) (a report filer with no ISIN has no listed security at all)");
        var size = int.TryParse(Commands.Option(args, "--missing"), out var s) ? s : 50;
        var picked = Sampling.Draw(withIsin, size, f => f.Identifier);
        var resolver = services.GetRequiredService<ISymbolResolver>();
        var equity = 0;
        var symbols = new List<string>();
        try
        {
            foreach (var filing in picked)
            {
                var isins = leiIsins[filing.Identifier].Take(10).ToList();
                var listings = await resolver.ResolveIsinsAsync(isins, cancellationToken);
                var stock = isins.Select((isin, i) => (Isin: isin, Listings: listings[i])).Where(x => x.Listings.Any(l => l.SecurityType is "Common Stock" or "ADR" or "Preference")).ToList();
                if (stock.Count > 0)
                {
                    equity++;
                    if (YahooSymbolMapper.Pick(stock[0].Listings, stock[0].Isin) is { } pick && YahooSymbolMapper.ToYahoo(pick.Ticker, pick.ExchCode) is { } symbol)
                    {
                        symbols.Add(symbol);
                    }
                }
            }

            var quotes = symbols.Count == 0 ? [] : (await services.GetRequiredService<IMarketDataProvider>().GetQuotesAsync(symbols, cancellationToken)).Select(q => q.Symbol).ToHashSet(StringComparer.OrdinalIgnoreCase);
            Console.WriteLine($"  sample of {picked.Count} missing issuers with an ISIN (seeded draw): with a listed share (OpenFIGI common stock/ADR/preference) {equity} ({100.0 * equity / Math.Max(1, picked.Count):0}%); with a Yahoo symbol {symbols.Count}; with a Yahoo quote {symbols.Count(quotes.Contains)}");
            Console.WriteLine($"  => about {missing.Count * symbols.Count(quotes.Contains) / Math.Max(1, picked.Count)} of the {missing.Count} missing issuers could be added as instruments with a price (extrapolated from {picked.Count}; the sample says it is one)");
        }
        catch (MarketSourceException ex)
        {
            Console.WriteLine($"  sample check NOT MEASURED ({ex.Code})");
        }
    }

    private static async Task<int> RegulatorsAsync(SourceClient client, CancellationToken cancellationToken)
    {
        Console.WriteLine("\n== Q6 fallbacks: what the regulators' public sites answer to a plain GET (no cookie, no challenge script)");
        foreach (var (label, url) in RegulatorPages)
        {
            var result = await client.GetAsync(url, $"regulators/{label.Replace(' ', '-')}.html", true, cancellationToken);
            var text = result.Ok ? await File.ReadAllTextAsync(result.Path, cancellationToken) : string.Empty;
            var challenge = ChallengeMarkers.Where(m => text.Contains(m, StringComparison.OrdinalIgnoreCase)).ToList();
            Console.WriteLine($"  {label}: HTTP {result.Status}, {text.Length} chars; bot-challenge markers: {(challenge.Count == 0 ? "none" : string.Join(",", challenge))}; mentions ESEF: {text.Contains("ESEF", StringComparison.OrdinalIgnoreCase)}; mentions 2027: {text.Contains("2027", StringComparison.Ordinal)}");
        }

        Console.WriteLine("  (what the CNMV offers for reports, and its terms of use, are read by a person and written in the report; the probe stops at any bot protection)");

        return 0;
    }

    private static async Task<int> ConceptsAsync(string[] args, IServiceProvider services, SourceClient client, bool refresh, CancellationToken cancellationToken)
    {
        var map = ConceptMap.Load("ifrs-concepts.json");
        var filings = await EsefIndex.LoadAsync(client, refresh, cancellationToken);
        var sample = await EuSample.BuildAsync(services, cancellationToken);
        var resolved = GleifProbe.ReadResolved();
        var year = DateTime.UtcNow.Year - 1;
        var (from, to) = Window(year);
        var (from24, _) = Window(year - 1);
        var latest = new List<(EuSampleItem Item, EsefFiling Filing)>();
        foreach (var item in sample)
        {
            if (LeiOf(item, resolved) is { } lei)
            {
                var filing = filings.Where(f => f.Identifier == lei && f.JsonUrl is not null && f.PeriodEnd >= from24).OrderByDescending(f => f.PeriodEnd).ThenByDescending(f => f.DateAdded).FirstOrDefault();
                if (filing is not null)
                {
                    latest.Add((item, filing));
                }
            }
        }

        latest = [.. latest.DistinctBy(x => x.Filing.Id)]; // two ISINs of one issuer are one report
        var max = int.TryParse(Commands.Option(args, "--max"), out var m) ? m : 600;
        var chosen = latest.Count <= max ? latest : Sampling.Stratified(latest, max, x => x.Item.Country, x => x.Item.Isin);
        Console.WriteLine($"== Q7 IFRS concepts. Population: sample companies with a report whose period ends on or after {from24:yyyy-MM-dd}: {latest.Count}; measured: {chosen.Count}{(latest.Count > max ? $" (stratified by country, seeded, from {latest.Count}; --max {max})" : " (all)")}. The latest such report of each.");

        var reports = new List<(EuSampleItem Item, EsefFiling Filing, EsefReport Report, long Bytes)>();
        var stopwatch = Stopwatch.StartNew();
        var failed = 0;
        long totalBytes = 0;
        var gate = new object();
        await Parallel.ForEachAsync(chosen, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = cancellationToken }, async (x, token) =>
        {
            var result = await client.GetAsync(EsefIndex.Base + x.Filing.JsonUrl, $"json/{x.Filing.Identifier}-{x.Filing.PeriodEnd:yyyyMMdd}-{x.Filing.Id}.json", refresh, token);
            if (!result.Ok)
            {
                Interlocked.Increment(ref failed);

                return;
            }

            using var document = JsonDocument.Parse(await File.ReadAllTextAsync(result.Path, token));
            var report = XbrlJsonReader.Read(document.RootElement);
            lock (gate)
            {
                totalBytes += result.Bytes;
                reports.Add((x.Item, x.Filing, report, result.Bytes));
            }
        });
        Console.WriteLine($"xBRL-JSON downloaded/read: {reports.Count} ok, {failed} failed (not measured); {SecUniverse.FormatBytes(totalBytes)}; mean {totalBytes / Math.Max(1, reports.Count) / 1024} KiB a report; {stopwatch.Elapsed.TotalSeconds:0}s wall time with 4 in parallel at 2 requests a second; peak working set {PeakMemory.Mebibytes} MiB");

        var aggregate = new ScanAggregate("IFRS latest report (current year and prior-year comparative)", map, years: 2);
        var scans = new List<(EuSampleItem Item, EsefReport Report, CompanyScan Scan)>();
        foreach (var (item, _, report, _) in reports)
        {
            var scan = CompanyFactsScan.NewScan(map);
            scan.HasIfrs = true;
            CompanyFactsScan.ScanCore(map, scan, report.Read);
            aggregate.Add(scan);
            scans.Add((item, report, scan));
        }

        aggregate.Print(printCandidates: true);
        Details(map, scans);
        await AnchorsAsync(args, client, map, reports, refresh, cancellationToken);

        return 0;
    }

    private static void Details(ConceptMap map, List<(EuSampleItem Item, EsefReport Report, CompanyScan Scan)> scans)
    {
        string Pct(int n, int of) => of == 0 ? "n/a" : $"{100.0 * n / of:0.0}%";
        var withAnnual = scans.Where(s => s.Scan.HasAnyAnnual).ToList();
        var gross = map.Figures.FindIndex(f => f.Figure == "grossProfit");
        var op = map.Figures.FindIndex(f => f.Figure == "operatingIncome");
        Console.WriteLine($"\nreports with a readable annual period: {withAnnual.Count}/{scans.Count}");
        Console.WriteLine($"WITHOUT ifrs-full:GrossProfit in the latest year: {Pct(withAnnual.Count(s => !s.Scan.Covered[gross][0]), withAnnual.Count)}");
        var byFunction = map.Markers.GetValueOrDefault("byFunction") ?? [];
        var byNature = map.Markers.GetValueOrDefault("byNature") ?? [];
        bool Has(EsefReport r, List<string> markers) => markers.Any(r.ByConcept.ContainsKey);
        Console.WriteLine($"income statement style from marker concepts: by function (cost of sales etc.) {Pct(withAnnual.Count(s => s.Report.ByConcept.ContainsKey("ifrs-full:CostOfSales")), withAnnual.Count)}; by nature markers {Pct(withAnnual.Count(s => Has(s.Report, byNature)), withAnnual.Count)}; no CostOfSales and no GrossProfit {Pct(withAnnual.Count(s => !s.Report.ByConcept.ContainsKey("ifrs-full:CostOfSales") && !s.Scan.Covered[gross][0]), withAnnual.Count)}");
        Console.WriteLine($"WITHOUT ifrs-full:ProfitLossFromOperatingActivities: {Pct(withAnnual.Count(s => !s.Scan.Covered[op][0]), withAnnual.Count)}; of those, with an own-extension duration fact whose name looks like an operating result (heuristic on the concept name): {Pct(withAnnual.Count(s => !s.Scan.Covered[op][0] && s.Report.ExtensionDurationFacts.Any(e => OperatingName(e.Concept))), withAnnual.Count(s => !s.Scan.Covered[op][0]))}");
        Console.WriteLine($"extension concepts: median share of a report's non-dimensional facts that use the issuer's own concept: {Median(withAnnual.Select(s => s.Report.NonDimensionalFacts == 0 ? 0.0 : 100.0 * s.Report.ExtensionFacts / s.Report.NonDimensionalFacts).ToList()):0.0}%; reports with at least one: {Pct(withAnnual.Count(s => s.Report.ExtensionFacts > 0), withAnnual.Count)}");
        Console.WriteLine($"reporting currency: {string.Join(", ", withAnnual.GroupBy(s => s.Report.Currency ?? "?").OrderByDescending(g => g.Count()).Take(8).Select(g => $"{g.Key}={g.Count()}"))}");
        Console.WriteLine($"non-calendar fiscal year: {Pct(withAnnual.Count(s => s.Scan.NonCalendarYear), withAnnual.Count)}; 52/53-week periods: {Pct(withAnnual.Count(s => s.Scan.Has5253WeekYears), withAnnual.Count)}");
        Console.WriteLine("latest-year coverage by country (key figures; countries with at least 8 reports): revenue / operating income / gross profit / operating cash flow / capex / diluted EPS");
        foreach (var group in withAnnual.GroupBy(s => s.Item.Country).Where(g => g.Count() >= 8).OrderByDescending(g => g.Count()))
        {
            string C(string figure) => Pct(group.Count(s => s.Scan.Covered[map.Figures.FindIndex(f => f.Figure == figure)][0]), group.Count());
            Console.WriteLine($"  {group.Key} (n={group.Count()}): {C("revenue")} / {C("operatingIncome")} / {C("grossProfit")} / {C("operatingCashFlow")} / {C("capex")} / {C("epsDiluted")}");
        }
    }

    private static bool OperatingName(string concept)
    {
        var name = concept[(concept.IndexOf(':', StringComparison.Ordinal) + 1)..];

        return OperatingNames.Any(k => name.Contains(k, StringComparison.OrdinalIgnoreCase));
    }

    private static double Median(List<double> values) => values.Count == 0 ? 0 : values.Order().ElementAt(values.Count / 2);

    private static async Task AnchorsAsync(string[] args, SourceClient client, ConceptMap map, List<(EuSampleItem Item, EsefFiling Filing, EsefReport Report, long Bytes)> reports, bool refresh, CancellationToken cancellationToken)
    {
        var size = int.TryParse(Commands.Option(args, "--packages"), out var n) ? n : 30;
        var candidates = reports.Where(r => r.Filing.PackageUrl is not null && r.Filing.PackageUrl.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)).ToList();
        var packages = Sampling.Stratified(candidates, size, r => r.Item.Country, r => r.Item.Isin);
        Console.WriteLine($"\n== Q7 anchoring: {packages.Count} report packages (stratified by country, seeded; from {candidates.Count} with a .zip package)");
        var rows = new List<(int Extensions, int Anchored, int Linkbases, Dictionary<string, bool> FigureViaAnchor, Dictionary<string, bool> FigureMissing)>();
        long bytes = 0;
        foreach (var (item, filing, report, _) in packages)
        {
            var result = await client.GetAsync(EsefIndex.Base + filing.PackageUrl, $"packages/{filing.Identifier}-{filing.PeriodEnd:yyyyMMdd}.zip", refresh, cancellationToken);
            if (!result.Ok)
            {
                continue;
            }

            bytes += result.Bytes;
            var anchors = AnchorScan.Read(result.Path, out var linkbases);
            var used = report.ExtensionConcepts;
            var viaAnchor = new Dictionary<string, bool>();
            var missing = new Dictionary<string, bool>();
            foreach (var figure in map.Figures.Where(f => f.Period == "duration" && f.Figure is "revenue" or "operatingIncome" or "grossProfit" or "netIncome" or "operatingCashFlow" or "capex"))
            {
                var direct = figure.Candidates.Any(c => report.ByConcept.ContainsKey(c));
                missing[figure.Figure] = !direct;
                viaAnchor[figure.Figure] = !direct && used.Any(u => report.ByConcept.ContainsKey(u) && anchors.TryGetValue(u, out var wider) && wider.Any(figure.Candidates.Contains));
            }

            rows.Add((used.Count, used.Count(u => anchors.ContainsKey(u)), linkbases, viaAnchor, missing));
            _ = item;
        }

        Console.WriteLine($"  packages read: {rows.Count} ({SecUniverse.FormatBytes(bytes)}); packages with a definition linkbase carrying wider-narrower arcs: {rows.Count(r => r.Linkbases > 0)}");
        var extensions = rows.Sum(r => r.Extensions);
        Console.WriteLine($"  extension concepts used in non-dimensional facts: {extensions}; anchored to an ifrs-full concept: {rows.Sum(r => r.Anchored)} ({100.0 * rows.Sum(r => r.Anchored) / Math.Max(1, extensions):0.0}%)");
        foreach (var figure in rows.SelectMany(r => r.FigureMissing.Keys).Distinct())
        {
            var missing = rows.Count(r => r.FigureMissing.GetValueOrDefault(figure));
            Console.WriteLine($"  {figure}: not found as ifrs-full in {missing}/{rows.Count} reports; of those, reachable through an anchored own concept in {rows.Count(r => r.FigureViaAnchor.GetValueOrDefault(figure))}");
        }
    }

    private static int ScanFixtures(string path)
    {
        var map = ConceptMap.Load("ifrs-concepts.json");
        var files = Directory.Exists(path) ? Directory.EnumerateFiles(path, "xbrl-json*.json").Order(StringComparer.Ordinal).ToList() : [path];
        var aggregate = new ScanAggregate("fixtures (xBRL-JSON)", map, years: 2);
        foreach (var file in files)
        {
            using var document = JsonDocument.Parse(File.ReadAllText(file));
            var report = XbrlJsonReader.Read(document.RootElement);
            var scan = CompanyFactsScan.NewScan(map);
            CompanyFactsScan.ScanCore(map, scan, report.Read);
            aggregate.Add(scan);
            Console.WriteLine($"{Path.GetFileName(file)}: non-dimensional facts {report.NonDimensionalFacts}, extension facts {report.ExtensionFacts}, currency {report.Currency}, latest annual end {scan.LatestAnnualEnd}, gross profit {(scan.Covered[map.Figures.FindIndex(f => f.Figure == "grossProfit")][0] ? "present" : "absent")}");
        }

        aggregate.Print(printCandidates: true);

        return 0;
    }
}

using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// Q2 and Q3 over the whole funnel-eligible US universe (not a sample): every company's <c>companyfacts</c> is read from the nightly zip, scanned against the draft concept map, and
/// reduced to coverage shares. The zip is read entry by entry from disk, one company in memory at a time; peak memory and the largest entry are reported for the Container App check.
/// </summary>
internal static class SecConcepts
{
    public static async Task<int> RunAsync(string[] args, SourceClient? sec, CancellationToken cancellationToken)
    {
        var map = ConceptMap.Load("us-gaap-concepts.json");
        if (Commands.Option(args, "--input") is { } input)
        {
            return ScanFixtures(input, map);
        }

        if (sec is null)
        {
            return 1;
        }

        var universe = await SecUniverse.BuildAsync(sec, args.Contains("--refresh"), cancellationToken);
        if (universe is null)
        {
            return 1;
        }

        var sicMap = SicMap.Load();
        var taxonomy = Drafts.Read<Taxonomy>("taxonomy.json");
        var operating = universe.Where(c => c.Exchange is "Nasdaq" or "NYSE" or "CBOE" && c.HasRecentAnnual && c.Tickers.Any(t => SecUniverse.Kind(c, t) == "operating-company")).ToList();
        var eligible = operating.Where(c => c.Sic is not null && sicMap.Industry(c.Sic) is { } industry && taxonomy.Funnel(industry) == "included").Select(c => c.Cik).ToHashSet();
        var operatingCiks = operating.Select(c => c.Cik).ToHashSet();
        Console.WriteLine($"population: {operatingCiks.Count} operating registrants on a US exchange with an annual report in the last 18 months; funnel-eligible (not bank, insurer, other financial, REIT, or unmapped SIC): {eligible.Count}");

        var head = await sec.HeadAsync(SecSource.CompanyFactsZipUrl, cancellationToken);
        Console.WriteLine($"companyfacts.zip: HTTP {head.Status}, {SecUniverse.FormatBytes(head.Length)}, accepts ranges: {head.AcceptsRanges}, last modified {head.LastModified}");
        var zip = await sec.GetAsync(SecSource.CompanyFactsZipUrl, "companyfacts.zip", args.Contains("--refresh"), cancellationToken);
        if (!zip.Ok)
        {
            Console.Error.WriteLine($"companyfacts.zip: not available (HTTP {zip.Status}).");

            return 1;
        }

        Console.WriteLine($"companyfacts.zip: {SecUniverse.FormatBytes(zip.Bytes)} on disk; download took {zip.Elapsed.TotalSeconds:0}s (cache: {zip.FromCache})");
        var all = new ScanAggregate("all operating registrants", map);
        var funnel = new ScanAggregate("funnel-eligible", map);
        var stopwatch = Stopwatch.StartNew();
        long largest = 0;
        long uncompressed = 0;
        var entries = 0;
        var found = new HashSet<long>();
        using (var archive = ZipFile.OpenRead(zip.Path))
        {
            Console.WriteLine($"zip entries: {archive.Entries.Count}");
            foreach (var entry in archive.Entries)
            {
                uncompressed += entry.Length;
                largest = Math.Max(largest, entry.Length);
                if (entry.Name.Length != 18 || !long.TryParse(entry.Name.AsSpan(3, 10), out var cik) || !operatingCiks.Contains(cik))
                {
                    continue;
                }

                await using var stream = entry.Open();
                using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
                var scan = CompanyFactsScan.Scan(document.RootElement, map);
                found.Add(cik);
                entries++;
                all.Add(scan);
                if (eligible.Contains(cik))
                {
                    funnel.Add(scan);
                }
            }
        }

        var process = Process.GetCurrentProcess();
        Console.WriteLine($"\nZIP SCAN: {entries} companies read in {stopwatch.Elapsed.TotalSeconds:0}s; zip total uncompressed {SecUniverse.FormatBytes(uncompressed)}; largest entry {SecUniverse.FormatBytes(largest)}; peak working set {PeakMemory.Mebibytes} MiB; GC heap {GC.GetTotalMemory(false) / 1048576} MiB");
        Console.WriteLine($"operating registrants with NO companyfacts entry in the zip: {operatingCiks.Count - found.Count} ({SecUniverse.Pct(operatingCiks.Count - found.Count, operatingCiks.Count)})");
        funnel.Print(printCandidates: true);
        funnel.PrintTraps();
        all.Print(printCandidates: false);

        return 0;
    }

    private static int ScanFixtures(string path, ConceptMap map)
    {
        var files = Directory.Exists(path) ? Directory.EnumerateFiles(path, "companyfacts*.json").Order(StringComparer.Ordinal).ToList() : [path];
        var aggregate = new ScanAggregate("fixtures", map);
        foreach (var file in files)
        {
            using var document = JsonDocument.Parse(File.ReadAllText(file));
            var scan = CompanyFactsScan.Scan(document.RootElement, map);
            aggregate.Add(scan);
            Console.WriteLine($"{Path.GetFileName(file)}: annual={scan.HasAnyAnnual} latest-end={scan.LatestAnnualEnd} years={scan.YearsOfHistory} non-calendar={scan.NonCalendarYear} restated-periods={scan.PeriodsRestated} point-in-time-matters={scan.PeriodsWherePointInTimeMatters}");
        }

        aggregate.Print(printCandidates: true);
        aggregate.PrintTraps();

        return 0;
    }
}

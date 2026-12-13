using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// Q1. Three ways to get the figures, measured with the same concept map: <c>frames</c> (one concept and one period for every company), <c>companyfacts</c> per company, and the nightly
/// zip, plus what the WEEKLY refresh has to touch (the companies that filed a periodic report: SEC daily index). Timings are from a laptop, not from the Container App.
/// </summary>
internal static class SecBulk
{
    private static readonly string[] PeriodicForms = ["10-K", "10-Q", "20-F", "40-F", "10-K/A", "10-Q/A", "20-F/A", "40-F/A", "10-KT"];

    public static async Task<int> RunAsync(string[] args, SourceClient sec, CancellationToken cancellationToken)
    {
        var refresh = args.Contains("--refresh");
        var universe = await SecUniverse.BuildAsync(sec, refresh, cancellationToken);
        if (universe is null)
        {
            return 1;
        }

        var map = ConceptMap.Load("us-gaap-concepts.json");
        var eligible = universe.Where(c => c.Exchange is "Nasdaq" or "NYSE" or "CBOE" && c.HasRecentAnnual && c.Tickers.Any(t => SecUniverse.Kind(c, t) == "operating-company")).ToList();
        Console.WriteLine($"== Q1 bulk source. Universe: {eligible.Count} operating registrants on a US exchange with an annual report in the last 18 months (census).");

        await FramesAsync(sec, map, refresh, cancellationToken);
        await PerCompanyAsync(args, sec, eligible, refresh, cancellationToken);
        await WeeklyAsync(sec, eligible, refresh, cancellationToken);
        Console.WriteLine("\nThe nightly zip is measured by 'probe-sec concepts' (download time, size, peak memory, entries read); its size and range support were printed above by HEAD.");

        return 0;
    }

    private static async Task FramesAsync(SourceClient sec, ConceptMap map, bool refresh, CancellationToken cancellationToken)
    {
        var year = DateTime.UtcNow.Year - 1;
        var periods = Enumerable.Range(year - 4, 5).ToList();
        var calls = 0;
        long bytes = 0;
        var seconds = 0.0;
        var failures = 0;
        var entities = new List<int>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var stopwatch = Stopwatch.StartNew();
        foreach (var figure in map.Figures)
        {
            foreach (var candidate in figure.Candidates.Where(c => c.StartsWith("us-gaap:", StringComparison.Ordinal)))
            {
                var unit = figure.Unit == "USD/shares" ? "USD-per-shares" : figure.Unit ?? "USD";
                foreach (var period in periods)
                {
                    var frame = figure.Period == "instant" ? $"CY{period}Q4I" : $"CY{period}";
                    var name = candidate[(candidate.IndexOf(':', StringComparison.Ordinal) + 1)..];
                    var result = await sec.GetAsync(SecSource.DataUrl($"api/xbrl/frames/us-gaap/{name}/{unit}/{frame}.json"), $"frames/{name}-{unit.Replace('/', '_')}-{frame}.json", refresh, cancellationToken);
                    calls++;
                    if (!result.Ok)
                    {
                        failures++;
                        continue;
                    }

                    bytes += result.Bytes;
                    seconds += result.Elapsed.TotalSeconds;
                    using var document = JsonDocument.Parse(await File.ReadAllTextAsync(result.Path, cancellationToken));
                    var data = document.RootElement.GetProperty("data");
                    if (period == periods[^1])
                    {
                        entities.Add(data.GetArrayLength());
                    }

                    if (keys.Count == 0 && data.GetArrayLength() > 0)
                    {
                        foreach (var property in data[0].EnumerateObject())
                        {
                            keys.Add(property.Name);
                        }
                    }
                }
            }
        }

        Console.WriteLine($"\nframes: {calls} calls (every candidate concept x 5 calendar periods; {failures} not found = no company reports that concept/period); {SecUniverse.FormatBytes(bytes)} downloaded; sum of response times {seconds:0}s; wall time {stopwatch.Elapsed.TotalSeconds:0}s (rate limited to {SecSource.RequestsPerSecond}/s)");
        Console.WriteLine($"  keys of one frame fact: {string.Join(", ", keys.Order(StringComparer.Ordinal))} -> filed date present: {keys.Contains("filed")}; start date present: {keys.Contains("start")}");
        Console.WriteLine($"  facts per concept in the latest period: median {Median(entities)}, max {entities.DefaultIfEmpty(0).Max()}; one value per company and period (the latest filed): {keys.Contains("accn")}");
        Console.WriteLine("  => frames carry no 'filed' date: the value known on a past date cannot be read from them.");
    }

    private static async Task PerCompanyAsync(string[] args, SourceClient sec, List<SecCompany> eligible, bool refresh, CancellationToken cancellationToken)
    {
        var size = int.TryParse(Commands.Option(args, "--sample"), out var s) ? s : 200;
        var sample = Sampling.Draw(eligible, size, c => c.Cik.ToString(CultureInfo.InvariantCulture));
        long bytes = 0;
        var ok = 0;
        var missing = 0;
        var seconds = 0.0;
        var stopwatch = Stopwatch.StartNew();
        foreach (var company in sample)
        {
            var result = await sec.GetAsync(SecSource.DataUrl($"api/xbrl/companyfacts/CIK{SecSource.Cik10(company.Cik)}.json"), $"companyfacts/CIK{SecSource.Cik10(company.Cik)}.json", refresh, cancellationToken);
            if (result.Ok)
            {
                ok++;
                bytes += result.Bytes;
                seconds += result.Elapsed.TotalSeconds;
            }
            else if (result.Status == 404)
            {
                missing++;
            }
        }

        var perCall = ok == 0 ? 0 : seconds / ok;
        Console.WriteLine($"\ncompanyfacts per company: sample {sample.Count} (seeded draw from the universe); ok {ok}, 404 (no XBRL facts) {missing}; {SecUniverse.FormatBytes(bytes)}; mean {perCall:0.00}s a call; wall time {stopwatch.Elapsed.TotalSeconds:0}s for {sample.Count} calls");
        if (ok > 0)
        {
            var scale = (double)eligible.Count / sample.Count;
            Console.WriteLine($"  extrapolated to {eligible.Count} companies: {eligible.Count} calls, about {SecUniverse.FormatBytes((long)(bytes * scale))}, at {SecSource.RequestsPerSecond}/s at least {eligible.Count / SecSource.RequestsPerSecond / 60:0} min of wall time");
        }
    }

    private static async Task WeeklyAsync(SourceClient sec, List<SecCompany> eligible, bool refresh, CancellationToken cancellationToken)
    {
        var universe = eligible.Select(c => c.Cik).ToHashSet();
        Console.WriteLine("\nweekly incremental (EDGAR daily index): companies of the universe that filed a periodic report (10-K, 10-Q, 20-F, 40-F and amendments)");
        var weeks = new List<(string Label, DateOnly From)>
        {
            ("latest week with an index (newest days come later)", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-14)),
            ("peak 10-K week (late Feb)", new DateOnly(DateTime.UtcNow.Year, 2, 23)),
            ("peak 10-Q week (early May)", new DateOnly(DateTime.UtcNow.Year, 5, 4)),
            ("quiet week (mid Jul)", new DateOnly(DateTime.UtcNow.Year, 7, 20)),
        };
        foreach (var (label, from) in weeks)
        {
            var ciks = new HashSet<long>();
            var files = 0;
            var rows = 0;
            for (var day = from; day < from.AddDays(7); day = day.AddDays(1))
            {
                if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || day > DateOnly.FromDateTime(DateTime.UtcNow))
                {
                    continue;
                }

                var quarter = (day.Month - 1) / 3 + 1;
                var name = $"form.{day:yyyyMMdd}.idx";
                var result = await sec.GetAsync($"https://www.sec.gov/Archives/edgar/daily-index/{day.Year}/QTR{quarter}/{name}", $"daily-index/{name}", refresh, cancellationToken);
                if (!result.Ok)
                {
                    continue;
                }

                files++;
                foreach (var line in File.ReadLines(result.Path))
                {
                    if (line.Length < 98)
                    {
                        continue;
                    }

                    var form = line[..12].Trim();
                    if (!PeriodicForms.Contains(form, StringComparer.Ordinal) || !long.TryParse(line.AsSpan(74, 12).Trim(), out var cik))
                    {
                        continue;
                    }

                    rows++;
                    if (universe.Contains(cik))
                    {
                        ciks.Add(cik);
                    }
                }
            }

            Console.WriteLine($"  {label,-28} index files {files}, periodic filings {rows}, distinct universe companies to refresh: {ciks.Count} -> {ciks.Count} companyfacts calls, about {ciks.Count / SecSource.RequestsPerSecond / 60:0.0} min at {SecSource.RequestsPerSecond}/s");
        }
    }

    private static int Median(List<int> values) => values.Count == 0 ? 0 : values.Order().ElementAt(values.Count / 2);
}

using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// Q8. ESEF identifies an issuer by LEI, the explorer by ISIN. Two ways from the ISIN to the LEI: GLEIF's ISIN-LEI relationship file (one download, read locally) and GLEIF's API
/// per ISIN (60 calls a minute). Both are measured on the same sample: the explorer's European stocks plus the index members. The API is asked for every ISIN the file did not
/// resolve and for a seeded 200 of the ones it did (to check that the two agree).
/// </summary>
internal static class GleifProbe
{
    public static string ResolvedPath() => Path.Combine(ToolHost.DataFolder(), "fundamentals", "gleif-resolved.json");

    public sealed record Resolution(string? File, string? Api, string? Wikidata = null);

    public static Dictionary<string, Resolution> ReadResolved() =>
        File.Exists(ResolvedPath()) ? JsonSerializer.Deserialize<Dictionary<string, Resolution>>(File.ReadAllText(ResolvedPath())) ?? [] : [];

    public static async Task<int> RunAsync(string[] args, IServiceProvider services, CancellationToken cancellationToken)
    {
        var refresh = args.Contains("--refresh");
        var sample = await EuSample.BuildAsync(services, cancellationToken);
        if (sample.Count == 0)
        {
            Console.Error.WriteLine("The sample is empty.");

            return 1;
        }

        Console.WriteLine($"== Q8 identifiers. Sample: {sample.Count} European stocks = the explorer's Xetra common stocks with an EU/EEA/UK/CH ISIN ({sample.Count(s => s.Source.StartsWith("explorer", StringComparison.Ordinal))}) plus index members not already there ({sample.Count(s => !s.Source.StartsWith("explorer", StringComparison.Ordinal))}).");
        using var gleif = new SourceClient("gleif", Commands.Option(args, "--user-agent") ?? "Mottainai-market/1.0 (private family finance app)", 1);
        using var esefClient = EsefIndex.Client(args);
        var esefLeis = (await EsefIndex.LoadAsync(esefClient, false, cancellationToken)).Where(f => f.IsLei).Select(f => f.Identifier).ToHashSet(StringComparer.Ordinal);
        var resolved = ReadResolved();

        var (fileLeis, leiIsins) = await ReadFileAsync(gleif, sample, esefLeis, refresh, cancellationToken);
        foreach (var item in sample)
        {
            resolved[item.Isin] = new Resolution(fileLeis.GetValueOrDefault(item.Isin), resolved.GetValueOrDefault(item.Isin)?.Api);
        }

        await ApiAsync(gleif, sample, resolved, args.Contains("--no-api"), cancellationToken);
        await WikidataAsync(sample, resolved, refresh, cancellationToken);
        await File.WriteAllTextAsync(ResolvedPath(), JsonSerializer.Serialize(resolved), cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(ToolHost.DataFolder(), "fundamentals", "gleif-lei-isins.json"), JsonSerializer.Serialize(leiIsins), cancellationToken);
        Print(sample, resolved);

        return 0;
    }

    private static async Task<(Dictionary<string, string> IsinToLei, Dictionary<string, List<string>> LeiToIsins)> ReadFileAsync(SourceClient gleif, List<EuSampleItem> sample, HashSet<string> esefLeis, bool refresh, CancellationToken cancellationToken)
    {
        var latest = await gleif.GetTextAsync("https://mapping.gleif.org/api/v2/isin-lei/latest", "isin-lei-latest.json", true, cancellationToken);
        if (latest is null)
        {
            Console.WriteLine("ISIN-LEI file: the 'latest' record is not available: NOT MEASURED");

            return ([], []);
        }

        using var meta = JsonDocument.Parse(latest);
        var attributes = meta.RootElement.GetProperty("data").GetProperty("attributes");
        var link = attributes.GetProperty("downloadLink").GetString()!;
        var fileName = attributes.GetProperty("fileName").GetString()!;
        var head = await gleif.HeadAsync(link, cancellationToken);
        var download = await gleif.GetAsync(link, fileName, refresh, cancellationToken);
        if (!download.Ok)
        {
            Console.WriteLine($"ISIN-LEI file: download failed (HTTP {download.Status}): NOT MEASURED");

            return ([], []);
        }

        Console.WriteLine($"ISIN-LEI file {fileName}: {SecUniverse.FormatBytes(head.Length ?? download.Bytes)} compressed, downloaded in {download.Elapsed.TotalSeconds:0}s (cache: {download.FromCache})");
        var wanted = sample.Select(s => s.Isin).ToHashSet(StringComparer.Ordinal);
        var isinToLei = new Dictionary<string, string>(StringComparer.Ordinal);
        var leiToIsins = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        long rows = 0;
        long uncompressed = 0;
        var stopwatch = Stopwatch.StartNew();
        using (var archive = ZipFile.OpenRead(download.Path))
        {
            foreach (var entry in archive.Entries.Where(e => e.Name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)))
            {
                uncompressed += entry.Length;
                using var reader = new StreamReader(entry.Open());
                _ = await reader.ReadLineAsync(cancellationToken);
                while (await reader.ReadLineAsync(cancellationToken) is { } line)
                {
                    rows++;
                    var comma = line.IndexOf(',', StringComparison.Ordinal);
                    if (comma < 0)
                    {
                        continue;
                    }

                    var lei = line[..comma].Trim('"');
                    var isin = line[(comma + 1)..].Trim('"');
                    if (wanted.Contains(isin))
                    {
                        isinToLei[isin] = lei;
                    }

                    if (esefLeis.Contains(lei))
                    {
                        if (!leiToIsins.TryGetValue(lei, out var list))
                        {
                            leiToIsins[lei] = list = [];
                        }

                        if (list.Count < 30)
                        {
                            list.Add(isin);
                        }
                    }
                }
            }
        }

        Console.WriteLine($"  {rows:N0} ISIN-LEI pairs ({SecUniverse.FormatBytes(uncompressed)} uncompressed) read in {stopwatch.Elapsed.TotalSeconds:0}s; peak working set {PeakMemory.Mebibytes} MiB; sample ISINs found: {isinToLei.Count}/{sample.Count}");

        return (isinToLei, leiToIsins);
    }

    private static async Task ApiAsync(SourceClient gleif, List<EuSampleItem> sample, Dictionary<string, Resolution> resolved, bool skip, CancellationToken cancellationToken)
    {
        if (skip)
        {
            return;
        }

        var unresolved = sample.Where(s => resolved[s.Isin].File is null).ToList();
        var check = Sampling.Draw(sample.Where(s => resolved[s.Isin].File is not null), 200, s => s.Isin);
        var todo = unresolved.Concat(check).DistinctBy(s => s.Isin).Where(s => resolved[s.Isin].Api is null).ToList();
        Console.WriteLine($"GLEIF API per ISIN: {todo.Count} calls to make ({unresolved.Count} the file did not resolve + a seeded {check.Count} it did, to compare), 1 a second");
        var stopwatch = Stopwatch.StartNew();
        var done = 0;
        var failed = 0;
        foreach (var item in todo)
        {
            var result = await gleif.GetAsync($"https://api.gleif.org/api/v1/lei-records?filter%5Bisin%5D={item.Isin}&fields%5Blei-records%5D=lei", $"isin/{item.Isin}.json", false, cancellationToken);
            if (!result.Ok)
            {
                failed++;
                continue;
            }

            using var document = JsonDocument.Parse(await File.ReadAllTextAsync(result.Path, cancellationToken));
            var lei = document.RootElement.GetProperty("data").EnumerateArray().Select(d => d.GetProperty("id").GetString()).FirstOrDefault();
            resolved[item.Isin] = resolved[item.Isin] with { Api = lei ?? string.Empty };
            if (++done % 100 == 0)
            {
                Console.WriteLine($"  {done}/{todo.Count}");
            }
        }

        Console.WriteLine($"  {done} answered, {failed} failed (not measured), {stopwatch.Elapsed.TotalSeconds:0}s for {gleif.Requests} calls");
    }

    // What the file and the API cannot resolve: does Wikidata state the issuer's LEI next to the ISIN?
    private static async Task WikidataAsync(List<EuSampleItem> sample, Dictionary<string, Resolution> resolved, bool refresh, CancellationToken cancellationToken)
    {
        using var wiki = new SourceClient("wikidata", "Mottainai-market/1.0 (private family finance app)", 1);
        var missing = sample.Where(s => resolved[s.Isin].File is null && string.IsNullOrEmpty(resolved[s.Isin].Api)).Select(s => s.Isin).ToList();
        var found = await Wikidata.LeisAsync(wiki, missing, refresh, cancellationToken);
        foreach (var (isin, lei) in found)
        {
            resolved[isin] = resolved[isin] with { Wikidata = lei };
        }

        Console.WriteLine($"Wikidata (ISIN P946 -> LEI P1278) on the {missing.Count} the file and the API could not resolve: {found.Count} resolved");
    }

    private static void Print(List<EuSampleItem> sample, Dictionary<string, Resolution> resolved)
    {
        string Pct(int n, int of) => of == 0 ? "n/a" : $"{100.0 * n / of:0.0}%";
        int With(IEnumerable<EuSampleItem> items, Func<Resolution, bool> predicate) => items.Count(i => predicate(resolved[i.Isin]));
        bool Api(Resolution r) => !string.IsNullOrEmpty(r.Api);
        bool File(Resolution r) => r.File is not null;
        Console.WriteLine("\nresolved ISIN -> LEI (api = measured only where it was asked: all the file's misses and a seeded 200 of its hits)");
        Console.WriteLine("country     n   file     file-miss->api   either");
        foreach (var group in sample.GroupBy(s => s.Country).OrderByDescending(g => g.Count()).Take(40))
        {
            var items = group.ToList();
            var misses = items.Where(i => !File(resolved[i.Isin])).ToList();
            Console.WriteLine($"{group.Key,-6} {items.Count,5}  {Pct(With(items, File), items.Count),7}  {Pct(With(misses, Api), misses.Count),9} ({With(misses, Api)}/{misses.Count})   {Pct(With(items, r => File(r) || Api(r)), items.Count),7}");
        }

        var all = sample;
        var fileMisses = all.Where(i => !File(resolved[i.Isin])).ToList();
        Console.WriteLine($"ALL    {all.Count,5}  {Pct(With(all, File), all.Count),7}  {Pct(With(fileMisses, Api), fileMisses.Count),9} ({With(fileMisses, Api)}/{fileMisses.Count})   {Pct(With(all, r => File(r) || Api(r)), all.Count),7}");
        var both = all.Where(i => File(resolved[i.Isin]) && Api(resolved[i.Isin])).ToList();
        Console.WriteLine($"agreement where both answered: {both.Count(i => resolved[i.Isin].File == resolved[i.Isin].Api)}/{both.Count}");
        var none = all.Where(i => !File(resolved[i.Isin]) && !Api(resolved[i.Isin]) && resolved[i.Isin].Wikidata is null).ToList();
        Console.WriteLine($"resolved by file, API or Wikidata: {Pct(all.Count - none.Count, all.Count)} ({all.Count - none.Count}/{all.Count})");
        Console.WriteLine($"left for MANUAL resolution: {none.Count}; by source: {string.Join(", ", none.GroupBy(i => i.Source).Select(g => $"{g.Key}={g.Count()}"))}; by country: {string.Join(", ", none.GroupBy(i => i.Country).OrderByDescending(g => g.Count()).Select(g => $"{g.Key}={g.Count()}"))}");
        var wikidata = all.Where(i => i.WikidataLei is not null).ToList();
        Console.WriteLine($"index members with a LEI in Wikidata that equals the file/API LEI: {wikidata.Count(i => i.WikidataLei == (resolved[i.Isin].File ?? resolved[i.Isin].Api))}/{wikidata.Count(i => resolved[i.Isin].File is not null || Api(resolved[i.Isin]))}");
    }
}

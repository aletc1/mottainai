using System.IO.Compression;
using System.Text;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// Q12. Can the 10-K (Item 1, 1A, 7) and the ESEF annual report (business, risks, outlook) be cut into sections reliably, how many tokens does each take, and what would storing them cost?
/// Tokens are an ESTIMATE (characters / 4 for English, / 3.5 otherwise): no model is called. The text itself stays in .market-data; the console prints counts and generic headings only.
/// </summary>
internal static class SectionsProbe
{
    public static async Task<int> RunAsync(string[] args, IServiceProvider services, CancellationToken cancellationToken)
    {
        var refresh = args.Contains("--refresh");
        var usCount = int.TryParse(Commands.Option(args, "--us"), out var u) ? u : 30;
        var euCount = int.TryParse(Commands.Option(args, "--eu"), out var e) ? e : 20;
        var spot = int.TryParse(Commands.Option(args, "--spot"), out var s) ? s : 10;
        if (usCount > 0)
        {
            using var sec = SecSource.Create(services);
            if (sec is not null)
            {
                await UsAsync(sec, usCount, spot, refresh, cancellationToken);
            }
        }

        if (euCount > 0)
        {
            await EuAsync(args, services, euCount, spot, refresh, cancellationToken);
        }

        return 0;
    }

    private static async Task UsAsync(SourceClient sec, int count, int spot, bool refresh, CancellationToken cancellationToken)
    {
        var universe = await SecUniverse.BuildAsync(sec, false, cancellationToken);
        var eligible = universe?.Where(c => c.PrimaryDocument is not null && c.PrimaryForm == "10-K" && c.HasRecentAnnual && c.Exchange is "Nasdaq" or "NYSE").ToList() ?? [];
        var sample = Sampling.Draw(eligible, count, c => c.Cik.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Console.WriteLine($"\n== Q12 US 10-K. Sample: {sample.Count} companies drawn (seeded) from the {eligible.Count} US-listed registrants whose latest annual report is a 10-K.");
        var rows = new List<(long Cik, int Chars, Dictionary<string, SectionCut> Cuts, string Text)>();
        foreach (var company in sample)
        {
            var url = $"https://www.sec.gov/Archives/edgar/data/{company.Cik}/{company.PrimaryAccession!.Replace("-", string.Empty, StringComparison.Ordinal)}/{company.PrimaryDocument}";
            var result = await sec.GetAsync(url, $"10k/{company.Cik}.html", refresh, cancellationToken);
            if (!result.Ok)
            {
                continue;
            }

            var text = HtmlText.ToText(await File.ReadAllTextAsync(result.Path, cancellationToken));
            rows.Add((company.Cik, text.Length, TenKSections.Cut(text).ToDictionary(c => c.Key), text));
        }

        Report("10-K", rows.Select(r => (r.Chars, r.Cuts, r.Text)).ToList(), ["1", "1a", "7"], spot, english: true);
    }

    private static async Task EuAsync(string[] args, IServiceProvider services, int count, int spot, bool refresh, CancellationToken cancellationToken)
    {
        using var client = EsefIndex.Client(args);
        var filings = await EsefIndex.LoadAsync(client, false, cancellationToken);
        var sample = await EuSample.BuildAsync(services, cancellationToken);
        var resolved = GleifProbe.ReadResolved();
        var from = new DateOnly(DateTime.UtcNow.Year - 2, 6, 30);
        var candidates = new List<(EuSampleItem Item, EsefFiling Filing)>();
        foreach (var item in sample)
        {
            if (EsefProbe.LeiOf(item, resolved) is { } lei && filings.Where(f => f.Identifier == lei && f.ReportUrl is not null && f.PeriodEnd >= from).OrderByDescending(f => f.PeriodEnd).FirstOrDefault() is { } filing)
            {
                candidates.Add((item, filing));
            }
        }

        candidates = [.. candidates.DistinctBy(c => c.Filing.Id)];
        var chosen = Sampling.Stratified(candidates, count, c => c.Item.Country, c => c.Item.Isin);
        Console.WriteLine($"\n== Q12 ESEF reports. Sample: {chosen.Count} reports, stratified by country (seeded) from {candidates.Count} sample companies with a hosted report; countries: {string.Join(", ", chosen.GroupBy(c => c.Item.Country).Select(g => $"{g.Key}={g.Count()}"))}");
        var rows = new List<(int Chars, Dictionary<string, SectionCut> Cuts, string Text)>();
        var structured = 0;
        var failed = 0;
        foreach (var (item, filing) in chosen)
        {
            var result = await client.GetAsync(EsefIndex.Base + filing.ReportUrl, $"report/{filing.Identifier}-{filing.PeriodEnd:yyyyMMdd}.html", refresh, cancellationToken);
            if (!result.Ok)
            {
                failed++;
                continue;
            }

            var text = HtmlText.ToText(await File.ReadAllTextAsync(result.Path, cancellationToken));
            var (cuts, headingTags) = EsefSections.Cut(text);
            structured += headingTags >= 5 ? 1 : 0;
            rows.Add((text.Length, cuts.ToDictionary(c => c.Key), text));
            _ = item;
        }

        Console.WriteLine($"reports read: {rows.Count} ({failed} not available); with at least 5 heading elements (structured HTML): {structured}");
        Report("ESEF report", rows, ["business", "risks", "outlook"], spot, english: false);
        EsefTextBlocks.Run(30);
    }

    private static void Report(string label, List<(int Chars, Dictionary<string, SectionCut> Cuts, string Text)> rows, string[] keys, int spot, bool english)
    {
        if (rows.Count == 0)
        {
            Console.WriteLine($"{label}: nothing could be read: NOT MEASURED");

            return;
        }

        var divisor = english ? 4.0 : 3.5;
        long Tokens(long chars) => (long)(chars / divisor);
        Console.WriteLine($"{label}: whole document median {Tokens(rows.Select(r => (long)r.Chars).Order().ElementAt(rows.Count / 2)):N0} estimated tokens (chars / {divisor}), p90 {Tokens(rows.Select(r => (long)r.Chars).Order().ElementAt((int)(rows.Count * 0.9))):N0}");
        var minimum = 3000;
        foreach (var key in keys)
        {
            var found = rows.Where(r => r.Cuts.ContainsKey(key)).ToList();
            var plausible = found.Where(r => r.Cuts[key].Length >= minimum).ToList();
            var lengths = plausible.Select(r => (long)r.Cuts[key].Length).Order().ToList();
            Console.WriteLine($"  {key,-9} found {found.Count}/{rows.Count}; plausible (at least {minimum} chars) {plausible.Count}/{rows.Count}" + (lengths.Count == 0 ? string.Empty : $"; tokens (estimate) median {Tokens(lengths[lengths.Count / 2]):N0}, p90 {Tokens(lengths[(int)(lengths.Count * 0.9)]):N0}, max {Tokens(lengths[^1]):N0}"));
        }

        var all = rows.Where(r => keys.All(k => r.Cuts.TryGetValue(k, out var c) && c.Length >= minimum)).ToList();
        Console.WriteLine($"  ALL {keys.Length} sections found and plausible: {all.Count}/{rows.Count}; in document order: {all.Count(r => keys.Zip(keys.Skip(1), (a, b) => r.Cuts[a].Start < r.Cuts[b].Start).All(x => x))}");
        var kept = rows.Select(r => string.Concat(keys.Where(k => r.Cuts.ContainsKey(k)).Select(k => r.Text.Substring(r.Cuts[k].Start, r.Cuts[k].Length)))).ToList();
        var raw = kept.Sum(k => (long)Encoding.UTF8.GetByteCount(k));
        long gzip = 0;
        foreach (var text in kept)
        {
            using var buffer = new MemoryStream();
            using (var stream = new GZipStream(buffer, CompressionLevel.Optimal, true))
            {
                stream.Write(Encoding.UTF8.GetBytes(text));
            }

            gzip += buffer.Length;
        }

        Console.WriteLine($"  stored text of the cut sections: {raw / rows.Count / 1024} KiB a report as text, {gzip / rows.Count / 1024} KiB gzipped (PostgreSQL compresses large text with TOAST)");
        Console.WriteLine("  spot check (generic headings and section lengths only):");
        foreach (var row in rows.Take(spot))
        {
            Console.WriteLine("    " + string.Join(" | ", keys.Select(k => row.Cuts.TryGetValue(k, out var c) ? $"{k}: \"{c.Heading}\" {c.Length / 1000}k chars" : $"{k}: -")));
        }
    }
}

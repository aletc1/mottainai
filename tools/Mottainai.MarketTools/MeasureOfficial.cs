using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Official;

namespace Mottainai.MarketTools;

/// <summary>
/// INV-5: runs the application's own SEC reader against the real bulk file from this machine and prints what the pull request has to state: how many companies were read, how long it took, the peak
/// working set and whether the temporary folder grew (it must not: the file is read by ranges). By default it reads every entry (the largest one sets the peak); <c>--companies</c> stops early for a quick try. Either way the file is read by ranges, never downloaded whole.
/// Needs the user-secret <c>Market:Sec:UserAgent</c> (a contact address; never printed). Output is counts and sizes only.
/// </summary>
internal static class MeasureOfficial
{
    public static async Task<int> RunAsync(string[] args, IServiceProvider services, CancellationToken cancellationToken)
    {
        if (args.Length >= 2 && args[1] == "esef")
        {
            return await MeasureEsefAsync(args, services, cancellationToken);
        }

        if (args.Length < 2 || args[1] != "sec")
        {
            Console.Error.WriteLine("usage: measure-official sec [--companies <n>]  (default: the whole archive, which is what sets the peak)\n       measure-official esef [--reports <n>] [--since-days <d>]");

            return 2;
        }

        var limit = Commands.Option(args, "--companies") is { } n ? int.Parse(n, System.Globalization.CultureInfo.InvariantCulture) : int.MaxValue;
        var source = services.GetRequiredService<ISecFilingsSource>();
        if (!source.IsConfigured)
        {
            Console.Error.WriteLine("Market:Sec:UserAgent is not set (user-secrets of src/Mottainai.Web or tools/Mottainai.MarketTools): it must carry a contact address.");

            return 2;
        }

        var temp = Path.GetTempPath();
        long TempBytes() => Directory.Exists(temp) ? new DirectoryInfo(temp).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Sum(f => { try { return f.Length; } catch (IOException) { return 0L; } }) : 0;
        var before = TempBytes();
        var (read, withYears, facts) = (0, 0, 0L);
        var clock = Stopwatch.StartNew();
        var completed = await source.ReadBulkCompanyFactsAsync(
            ConceptMap.UsGaap,
            _ => read < limit,
            (_, company) =>
            {
                read++;
                facts += company.ByConcept.Values.Sum(v => v.Count);
                withYears += company.ByConcept.Count > 0 ? 1 : 0;

                return Task.FromResult(read < limit);
            },
            cancellationToken);
        clock.Stop();

        Console.WriteLine($"companies read: {read} ({withYears} with mapped facts, {facts} facts); archive fully read: {completed}");
        Console.WriteLine($"elapsed: {clock.Elapsed.TotalSeconds:0.0} s; peak working set (floor of the real peak): {Fundamentals.PeakMemory.Mebibytes} MiB");
        Console.WriteLine($"temporary folder growth: {(TempBytes() - before) / 1024} KiB (0 means the file was read by ranges and never stored)");

        return 0;
    }

    /// <summary>
    /// The application's own ESEF reader on real reports, one at a time as the nightly run does: for each, how many facts the report holds, how many the map kept, the fiscal years and figures the builder
    /// made of them, the notes kept, the time and the peak working set so far. No name, identifier or figure is printed.
    /// </summary>
    private static async Task<int> MeasureEsefAsync(string[] args, IServiceProvider services, CancellationToken cancellationToken)
    {
        var count = int.Parse(Commands.Option(args, "--reports") ?? "10", System.Globalization.CultureInfo.InvariantCulture);
        var sinceDays = int.Parse(Commands.Option(args, "--since-days") ?? "60", System.Globalization.CultureInfo.InvariantCulture);
        var source = services.GetRequiredService<IEuropeanFilingsSource>();
        var page = await source.GetIndexAsync(DateTimeOffset.UtcNow.AddDays(-sinceDays), 1000, 1, cancellationToken);
        var entries = page.Entries.Where(e => e.JsonUrl is not null).Take(count).ToList();
        Console.WriteLine($"index: {page.Total} reports since {sinceDays} days ago; reading {entries.Count}");
        var temp = Path.GetTempPath();
        long TempBytes() => Directory.Exists(temp) ? new DirectoryInfo(temp).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Sum(f => { try { return f.Length; } catch (IOException) { return 0L; } }) : 0;
        var before = TempBytes();
        var clock = Stopwatch.StartNew();
        foreach (var entry in entries)
        {
            var one = Stopwatch.StartNew();
            var filed = DateOnly.FromDateTime((entry.PublishedAt ?? entry.AddedAt).UtcDateTime);
            var report = new EsefReportRef(entry.ReportId, filed, entry.PublishedAt is null ? "date-added" : "published");
            try
            {
                var read = await source.ReadReportAsync(entry.JsonUrl!, ConceptMap.Ifrs, report, true, cancellationToken);
                if (read is null)
                {
                    Console.WriteLine("  report gone");
                    continue;
                }

                var accounts = OfficialYearsBuilder.Build(read.Facts, ConceptMap.Ifrs, new FxTable([]));
                var years = accounts.Current;
                var latest = years.Count > 0 ? years[^1] : null;
                Console.WriteLine($"  {read.FactCount,7} facts, {read.Facts.ByConcept.Sum(c => c.Value.Count),5} kept, {years.Count} years, latest has {latest?.Figures.Count ?? 0} figures ({latest?.Currency}), {read.Notes.Count} notes ({read.Notes.Sum(n => n.Html.Length) / 1024} KiB html), {one.Elapsed.TotalSeconds:0.0} s");
            }
            catch (MarketSourceException ex)
            {
                Console.WriteLine($"  failed: {ex.Code}");
            }
        }

        Console.WriteLine($"elapsed: {clock.Elapsed.TotalSeconds:0.0} s; peak working set (floor of the real peak): {Fundamentals.PeakMemory.Mebibytes} MiB; temporary folder growth: {(TempBytes() - before) / 1024} KiB");

        return 0;
    }
}


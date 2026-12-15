using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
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
        if (args.Length < 2 || args[1] != "sec")
        {
            Console.Error.WriteLine("usage: measure-official sec [--companies <n>]  (default: the whole archive, which is what sets the peak)");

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
        long TempBytes() => Directory.Exists(temp) ? new DirectoryInfo(temp).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => { try { return f.Length; } catch (IOException) { return 0L; } }) : 0;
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
}

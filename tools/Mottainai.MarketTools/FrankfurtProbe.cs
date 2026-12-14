using Microsoft.Extensions.DependencyInjection;
using Mottainai.Web.Application.Market;

namespace Mottainai.MarketTools;

/// <summary>
/// Börse Frankfurt's "All tradable instruments" file read through the application's own client (its pacing, its timeouts, the streaming read): proves that the 44 MB download holds under the
/// pipeline, and prints counts only (per type, per home market, whether a stock the Xetra file lacks is there). No row is printed.
/// </summary>
internal static class FrankfurtProbe
{
    public static async Task<int> RunAsync(string[] args, IServiceProvider services, CancellationToken cancellationToken)
    {
        var started = DateTime.UtcNow;
        var instruments = await services.GetRequiredService<IFrankfurtInstrumentSource>().GetAllAsync(cancellationToken);
        Console.WriteLine($"Frankfurt stocks and ETPs (active): {instruments.Count} in {(DateTime.UtcNow - started).TotalSeconds:0} s; peak working set so far {Fundamentals.PeakMemory.Mebibytes} MiB");
        Console.WriteLine("by instrument type:");
        foreach (var group in instruments.GroupBy(i => i.InstrumentType ?? "(none)").OrderByDescending(g => g.Count()))
        {
            Console.WriteLine($"    {group.Key,-12} {group.Count()}");
        }

        Console.WriteLine("stocks by home market (top 12):");
        foreach (var group in instruments.Where(i => i.InstrumentType == "CS").GroupBy(i => i.PrimaryMic ?? "(none)").OrderByDescending(g => g.Count()).Take(12))
        {
            Console.WriteLine($"    {group.Key,-12} {group.Count()}");
        }

        var xetra = await services.GetRequiredService<IXetraInstrumentSource>().GetAllAsync(cancellationToken);
        var xetraIsins = xetra.Select(i => i.Isin).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Console.WriteLine($"Xetra: {xetra.Count}; only Frankfurt: {instruments.Select(i => i.Isin).Distinct().Count(i => !xetraIsins.Contains(i))}");
        foreach (var isin in args.Skip(1).Where(a => !a.StartsWith("--", StringComparison.Ordinal)).DefaultIfEmpty("JP3726800000"))
        {
            Console.WriteLine($"{isin} in Frankfurt: {(instruments.Any(i => string.Equals(i.Isin, isin, StringComparison.OrdinalIgnoreCase)) ? "yes" : "no")}; in Xetra: {(xetraIsins.Contains(isin) ? "yes" : "no")}");
        }

        return 0;
    }
}

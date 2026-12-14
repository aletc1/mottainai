
namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>
/// INV-4 step 0, part "catalogue": no Yahoo call. The census of the catalogue's common stocks per home market, the MICs my table does not map yet, and OpenFIGI's answer for the sample: is there a
/// listing on the home exchange (the symbol the fundamentals would be asked for), and what kind of security is it. Resolved listings are cached for the coverage run.
/// </summary>
internal static class CataloguePart
{
    public static async Task<int> RunAsync(string[] args, IServiceProvider services, CancellationToken cancellationToken)
    {
        var catalogue = await StockCatalogue.LoadAsync(services, cancellationToken);
        CoverageProbe.PrintCatalogue(catalogue);

        var unmapped = catalogue.Where(c => c.Mic is not null && HomeMics.Info(c.Mic) is null).GroupBy(c => c.Mic!).OrderByDescending(g => g.Count()).ToList();
        Console.WriteLine($"\nhome markets my MIC table does not map: {unmapped.Count} MICs, {unmapped.Sum(g => g.Count()):N0} stocks. Largest: {string.Join(", ", unmapped.Take(15).Select(g => $"{g.Key} {g.Count()}"))}");
        var noMic = catalogue.Count(c => c.Mic is null);
        Console.WriteLine($"stocks with no home market at all (no Frankfurt row and an ISIN prefix not in the table): {noMic:N0}");

        var draw = int.Parse(Commands.Option(args, "--draw") ?? "70", System.Globalization.CultureInfo.InvariantCulture);
        var sample = CoverageProbe.Drawn(catalogue, draw);
        var figi = new FigiCache();
        await figi.ResolveAsync(services, sample.Select(s => s.Isin), cancellationToken);
        Console.WriteLine($"\n== OpenFIGI home listing on the sample ({sample.Count} stocks, up to {draw} per market)");
        Console.WriteLine($"{"market",-12} {"drawn",5} {"home listing",13} {"no listing on the home exchange",32} {"MIC not mapped",15}");
        foreach (var group in HomeMics.Groups)
        {
            var rows = sample.Where(s => s.Group == group).ToList();
            if (rows.Count == 0)
            {
                continue;
            }

            var outcomes = rows.Select(r => figi.HomeListing(r).Why).ToList();
            Console.WriteLine($"{group,-12} {rows.Count,5} {Pct(outcomes.Count(o => o == "ok"), rows.Count),13} {Pct(outcomes.Count(o => o is "no-home-listing" or "figi-missing"), rows.Count),32} {Pct(outcomes.Count(o => o == "no-mapping"), rows.Count),15}");
        }

        if (args.Contains("--diagnose"))
        {
            Console.WriteLine("\n== Diagnosis: sampled stocks with no home listing, by MIC (the exchange codes OpenFIGI does list for them)");
            foreach (var group in sample.Where(s => HomeMics.Info(s.Mic) is not null && figi.HomeListing(s).Why != "ok").GroupBy(s => s.Mic!).OrderByDescending(g => g.Count()))
            {
                var codes = group.SelectMany(s => figi.Of(s.Isin).Select(l => l.ExchCode ?? "?")).GroupBy(c => c).OrderByDescending(c => c.Count()).Take(6).Select(c => $"{c.Key} {c.Count()}");
                Console.WriteLine($"   {group.Key} ({HomeMics.GroupOf(group.Key)}): {group.Count()} without; OpenFIGI offers {string.Join(", ", codes)}");
            }

            Console.WriteLine("\n== Unmapped MICs in the sample: OpenFIGI exchange codes of their listings");
            foreach (var group in sample.Where(s => HomeMics.Info(s.Mic) is null).GroupBy(s => s.Mic ?? "(none)").OrderByDescending(g => g.Count()).Take(25))
            {
                var codes = group.SelectMany(s => figi.Of(s.Isin).Select(l => l.ExchCode ?? "?")).GroupBy(c => c).OrderByDescending(c => c.Count()).Take(4).Select(c => $"{c.Key} {c.Count()}");
                Console.WriteLine($"   {group.Key}: {group.Count()}; {string.Join(", ", codes)}");
            }
        }

        Console.WriteLine("\nOpenFIGI security type of the home listing (all markets):");
        foreach (var g in sample.Select(s => figi.HomeListing(s).SecurityType ?? "(none)").GroupBy(t => t).OrderByDescending(g => g.Count()).Take(10))
        {
            Console.WriteLine($"   {g.Key,-28} {g.Count()}");
        }

        return 0;
    }

    private static string Pct(int count, int of) => of == 0 ? "n/a" : $"{100.0 * count / of:0}%";
}

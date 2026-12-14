namespace Mottainai.MarketTools;

internal static class Commands
{
    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length == 0)
        {
            return Usage();
        }

        Fundamentals.PeakMemory.Start();
        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cancellation.Cancel();
        };

        switch (args[0])
        {
            case "probe-catalogue":
                return await CatalogueProbe.RunAsync(cancellation.Token);
            case "probe-xetra":
                return await XetraProbe.RunAsync(args, cancellation.Token);
            case "probe-frankfurt":
                return await RunWithServicesAsync(args, FrankfurtProbe.RunAsync, cancellation.Token);
            case "coverage":
                return await CoverageRun.RunAsync(args, cancellation.Token);
            case "verify-reference":
                return await VerifyReference.RunAsync(args, cancellation.Token);
            case "probe-gleif":
                return await RunWithServicesAsync(args, Fundamentals.GleifProbe.RunAsync, cancellation.Token);
            case "probe-esef":
                return await Fundamentals.EsefProbe.RunAsync(args, cancellation.Token);
            case "probe-taxonomy":
                return await RunWithServicesAsync(args, Fundamentals.TaxonomyProbe.RunAsync, cancellation.Token);
            case "probe-sections":
                return await RunWithServicesAsync(args, Fundamentals.SectionsProbe.RunAsync, cancellation.Token);
            case "probe-fundamentals":
                return await RunWithServicesAsync(args, Fundamentals.Yahoo.YahooProbe.RunAsync, cancellation.Token);
            case "measure-official":
                return await RunWithServicesAsync(args, MeasureOfficial.RunAsync, cancellation.Token);
            case "probe-sec":
                return await Fundamentals.SecProbe.RunAsync(args, cancellation.Token);
            default:
                return Usage();
        }
    }

    private static async Task<int> RunWithServicesAsync(string[] args, Func<string[], IServiceProvider, CancellationToken, Task<int>> run, CancellationToken cancellationToken)
    {
        await using var services = ToolHost.BuildServices(args);

        return await run(args, services, cancellationToken);
    }

    public static string? Option(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);

        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static int Usage()
    {
        Console.Error.WriteLine("""
            usage: dotnet run --project tools/Mottainai.MarketTools -- <command>
              probe-catalogue                   what Trade Republic's public browse page offers without a login or a bot token (observation only)
              probe-xetra [--url <csv>]         the Deutsche Boerse "All tradable instruments" CSV for Xetra: counts per instrument type
              probe-frankfurt [<isin>...]       the Boerse Frankfurt "All tradable instruments" CSV through the application's own client: counts per type and home market, and whether the ISINs are there
              coverage [--size 30] [--types stock,etp] [--reference] [--only yahoo,profile,wikipedia]
                                                do the sources cover a sample per asset type (symbol, quote, 1y of history, profile, Wikipedia)
              verify-reference [--reference <file>] [--diagnose]
                                                compares the application's metrics with the values read off the reference screens (local file, git-ignored)
            probe-fundamentals labels|endpoints|coverage|german-line|lei|taxonomy|official|pace [--rpm 20] [--per-market 40] [--small 8] [--draw 70]
                                              INV-4 step 0: Yahoo's fundamentals per home market (coverage, endpoints, German line vs home line, LEI, industry map, SEC/ESEF contrast). Cached and resumable in .market-data/yahoo-fundamentals/.
            probe-sec bulk|concepts|universe [--refresh] [--sample 200] [--no-figi] [--input <fixtures>]
                                              INV-3 (US): the bulk source (Q1), the US GAAP concept map and point in time (Q2, Q3), industry and which listings are stocks (Q4, Q5, Q13).
                                              Needs the user-secret MarketTools:Sec:UserAgent (a contact address; never committed).
            measure-official sec [--companies <n>]
                                              INV-5: the application's own SEC reader on the real bulk file (all of it unless --companies), by ranges: companies read, time, peak working set and temporary-folder growth (counts and sizes only). Needs the user-secret Market:Sec:UserAgent.
            probe-gleif [--no-api] [--refresh]
                                              INV-3 (Europe, Q8): ISIN -> LEI with GLEIF's ISIN-LEI file and with its API, on the explorer's European stocks and the index members.
            probe-esef members|coverage|concepts|regulators [--max 600] [--packages 30] [--missing 50] [--refresh] [--input <fixtures>]
                                              INV-3 (Europe): members builds the index member lists (local); coverage is Q6, Q9, Q13 and the timing of Q14; concepts is Q7 (IFRS map, extensions, anchoring).
            probe-taxonomy [--collect-wikidata] [--refresh]
                                              INV-3 (Q11): accuracy of SIC, Finnhub's industry and Wikidata's industry (P452), and of the chain, on 50 hand labels (.market-data/labels.json).
            probe-sections [--us 30] [--eu 20] [--spot 10] [--refresh]
                                              INV-3 (Q12): cut 10-Ks (Items 1, 1A, 7) and ESEF reports (business, risks, outlook) into sections; reliability, estimated tokens, storage.
            Output is aggregates and yes/no flags. Raw responses go to .market-data/ (git-ignored).
            """);

        return 2;
    }
}

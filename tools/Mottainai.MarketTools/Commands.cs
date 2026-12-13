namespace Mottainai.MarketTools;

internal static class Commands
{
    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length == 0)
        {
            return Usage();
        }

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
            case "coverage":
                return await CoverageRun.RunAsync(args, cancellation.Token);
            case "verify-reference":
                return await VerifyReference.RunAsync(args, cancellation.Token);
            default:
                return Usage();
        }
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
              coverage [--size 30] [--types stock,etp] [--reference] [--only yahoo,profile,wikipedia]
                                                do the sources cover a sample per asset type (symbol, quote, 1y of history, profile, Wikipedia)
              verify-reference [--reference <file>] [--diagnose]
                                                compares the application's metrics with the values read off the reference screens (local file, git-ignored)
            Output is aggregates and yes/no flags. Raw responses go to .market-data/ (git-ignored).
            """);

        return 2;
    }
}

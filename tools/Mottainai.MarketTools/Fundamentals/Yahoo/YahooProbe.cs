namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>INV-4 step 0 entry point: <c>probe-fundamentals labels|endpoints|coverage|...</c>. Each part is resumable (raw answers are cached under <c>.market-data/yahoo-fundamentals/</c>).</summary>
internal static class YahooProbe
{
    public static async Task<int> RunAsync(string[] args, IServiceProvider services, CancellationToken cancellationToken)
    {
        var part = args.Length > 1 ? args[1] : string.Empty;
        switch (part)
        {
            case "labels":
                return await LabelFile.WriteAsync(services, cancellationToken);
            case "endpoints":
                return await EndpointsProbe.RunAsync(args, cancellationToken);
            case "lei":
                return await LeiProbe.RunAsync(args, services, cancellationToken);
            case "taxonomy":
                return await YahooTaxonomyProbe.RunAsync(args, services, cancellationToken);
            case "german-line":
                return await GermanLineProbe.RunAsync(args, services, cancellationToken);
            case "official":
                return await OfficialProbe.RunAsync(args, services, cancellationToken);
            case "pace":
                return await PaceProbe.RunAsync(args, cancellationToken);
            case "catalogue":
                return await CataloguePart.RunAsync(args, services, cancellationToken);
            case "variants":
                return await VariantsProbe.RunAsync(args, cancellationToken);
            case "coverage":
                return await CoverageProbe.RunAsync(args, services, cancellationToken);
            default:
                Console.Error.WriteLine("usage: probe-fundamentals labels|endpoints|coverage|german-line|lei|taxonomy|official|pace [--rpm 20] [--per-market 40] [--small 8] [--draw 70]");

                return 2;
        }
    }
}

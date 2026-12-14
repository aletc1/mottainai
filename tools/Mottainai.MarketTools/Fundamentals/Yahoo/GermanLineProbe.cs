using System.Globalization;

namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>
/// INV-4 step 0, part "german-line": for stocks only Frankfurt lists, are the fundamentals and the quote on the German-line Yahoo symbol the same as on the home symbol, or only on the home
/// line? Decides whether pricing the home line (and fetching fundamentals there) is necessary or a nicety.
/// </summary>
internal static class GermanLineProbe
{
    private static readonly (string ExchCode, string Suffix)[] GermanLines = [("GY", ".DE"), ("GR", ".DE"), ("GF", ".F"), ("GS", ".SG"), ("GM", ".MU"), ("GD", ".DU"), ("GB", ".BE"), ("GH", ".HM"), ("GI", ".HA")];

    public static async Task<int> RunAsync(string[] args, IServiceProvider services, CancellationToken cancellationToken)
    {
        var catalogue = await StockCatalogue.LoadAsync(services, cancellationToken);
        var onlyFrankfurt = catalogue.Where(c => c.InFrankfurt && !c.InXetra && c.Group is not "Germany" and not "Other").ToList();
        var sample = Sampling.Stratified(onlyFrankfurt, 30, c => c.Group, c => c.Isin);
        Console.WriteLine($"== Home line vs German line: {sample.Count} Frankfurt-only stocks of {onlyFrankfurt.Count:N0}, spread over the home markets ({string.Join(", ", sample.GroupBy(s => s.Group).Select(g => $"{g.Key} {g.Count()}"))})");

        var figi = new FigiCache();
        await figi.ResolveAsync(services, sample.Select(s => s.Isin), cancellationToken);
        using var yahoo = new YahooClient(double.Parse(Commands.Option(args, "--rpm") ?? "20", CultureInfo.InvariantCulture));
        var pairs = 0;
        var homeHas = 0;
        var germanHas = 0;
        var equal = 0;
        var comparable = 0;
        var germanCurrencyEur = 0;
        var noGermanSymbol = 0;
        foreach (var row in sample)
        {
            var (home, _, _) = figi.HomeListing(row);
            var germanListing = GermanLines.Select(g => (g.Suffix, Listing: figi.Of(row.Isin).FirstOrDefault(l => l.ExchCode == g.ExchCode && l.Ticker is not null))).FirstOrDefault(x => x.Listing is not null);
            if (home is null)
            {
                continue;
            }

            if (germanListing.Listing is null)
            {
                noGermanSymbol++;
                continue;
            }

            pairs++;
            var german = germanListing.Listing.Ticker!.Trim().ToUpperInvariant() + germanListing.Suffix;
            var homeSeries = await Series(yahoo, home, cancellationToken);
            var germanSeries = await Series(yahoo, german, cancellationToken);
            homeHas += homeSeries is { } h && h.Years("netIncome") > 0 ? 1 : 0;
            germanHas += germanSeries is { } g && g.Years("netIncome") > 0 ? 1 : 0;
            if (homeSeries is { } a && germanSeries is { } b && a.Latest("netIncome") is { } x && b.Latest("netIncome") is { } y)
            {
                comparable++;
                equal += x == y ? 1 : 0;
            }

            var quote = await yahoo.QuoteAsync([german], $"v7/german-{YahooClient.Safe(german)}.json", cancellationToken);
            if (quote.Ok && YahooParsing.Quotes(quote.Body!) is [{ Currency: "EUR" }, ..])
            {
                germanCurrencyEur++;
            }

            if (yahoo.Blocked)
            {
                break;
            }
        }

        Console.WriteLine($"stocks with both a home symbol and a German-line symbol in OpenFIGI: {pairs} (no German-line listing at all: {noGermanSymbol})");
        Console.WriteLine($"fundamentals (net income, 1+ years) on the home symbol: {homeHas}/{pairs}; on the German-line symbol: {germanHas}/{pairs}");
        Console.WriteLine($"where both have net income: identical latest value {equal}/{comparable} (the German line reports in the accounts' currency, or does not)");
        Console.WriteLine($"German-line quote currency is EUR for {germanCurrencyEur}/{pairs}: the price would be a euro conversion of the home price at Frankfurt's own rate, not the home price");
        Console.WriteLine($"Yahoo calls made in this part: {yahoo.Requests} (429s: {yahoo.Throttled}{(yahoo.Blocked ? "; STOPPED, the rest is NOT MEASURED" : string.Empty)})");

        return 0;
    }

    private static async Task<SeriesResult?> Series(YahooClient yahoo, string symbol, CancellationToken cancellationToken)
    {
        var reply = await yahoo.TimeseriesAsync(symbol, "annual", YahooFigure.AnnualTypes(YahooFigure.All), false, null, cancellationToken);

        return reply.Ok ? YahooParsing.Series(reply.Body!, "annual") : null;
    }
}

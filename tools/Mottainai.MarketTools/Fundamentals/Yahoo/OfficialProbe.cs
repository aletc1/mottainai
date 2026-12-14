using System.Globalization;
using System.Text.Json;

namespace Mottainai.MarketTools.Fundamentals.Yahoo;

/// <summary>
/// INV-4 step 0, part "official": Yahoo's annual figures against the official ones for the same fiscal year end (within 10 days), on stocks of the coverage sample. US: SEC
/// <c>companyfacts</c> through the INV-3 reader. Europe: the ESEF report of filings.xbrl.org found by LEI. The share within +-2 % per figure, and what explains the rest. Local only: no value is printed
/// against a company, only counts per figure.
/// </summary>
internal static class OfficialProbe
{
    private const decimal Tolerance = 0.02m;

    // Yahoo figure -> the draft concept-map figure it is compared with.
    private static readonly (string Yahoo, string Official)[] Pairs =
    [
        ("revenue", "revenue"), ("operatingIncome", "operatingIncome"), ("netIncome", "netIncome"), ("operatingCashFlow", "operatingCashFlow"),
        ("capex", "capex"), ("totalAssets", "totalAssets"), ("totalDebt", "debt"), ("dilutedShares", "dilutedShares"),
    ];

    private sealed class Tally
    {
        public int Comparable { get; set; }

        public int Within { get; set; }

        public int YahooHigher { get; set; }

        public int YahooLower { get; set; }

        public int ExplainedByLeases { get; set; }

        public int OtherUnit { get; set; }
    }

    public static async Task<int> RunAsync(string[] args, IServiceProvider services, CancellationToken cancellationToken)
    {
        var results = StockResult.Read().Where(r => r.Cohort == "large" && r.SeriesFetched && r.Symbol is not null).ToList();
        if (results.Count == 0)
        {
            Console.Error.WriteLine("Run 'coverage' first.");

            return 1;
        }

        using var yahoo = new YahooClient(double.Parse(Commands.Option(args, "--rpm") ?? "20", CultureInfo.InvariantCulture));
        var us = await UsAsync(args, services, yahoo, results, cancellationToken);
        var eu = await EuropeAsync(yahoo, results, cancellationToken);

        return us && eu ? 0 : 1;
    }

    private static async Task<bool> UsAsync(string[] args, IServiceProvider services, YahooClient yahoo, List<StockResult> results, CancellationToken cancellationToken)
    {
        using var sec = SecSource.Create(services);
        if (sec is null)
        {
            Console.WriteLine("US vs SEC: NOT MEASURED (no SEC contact secret)");

            return false;
        }

        var tickersText = await sec.GetTextAsync(SecSource.TickersUrl, "company_tickers_exchange.json", false, cancellationToken);
        if (tickersText is null)
        {
            Console.WriteLine("US vs SEC: NOT MEASURED (the ticker list did not answer)");

            return false;
        }

        using var tickers = JsonDocument.Parse(tickersText);
        var byTicker = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in tickers.RootElement.GetProperty("data").EnumerateArray())
        {
            byTicker.TryAdd(SecUniverse.NormaliseTicker(row[2].GetString() ?? string.Empty), row[0].GetInt64());
        }

        var sample = results.Where(r => r.Group is "NYSE" or "Nasdaq" && !r.Symbol!.Contains('.', StringComparison.Ordinal) && byTicker.ContainsKey(SecUniverse.NormaliseTicker(r.Symbol)))
            .Take(int.Parse(Commands.Option(args, "--us") ?? "30", CultureInfo.InvariantCulture)).ToList();
        Console.WriteLine($"\n== Yahoo vs SEC companyfacts: {sample.Count} US companies (the first of the large cohort that match an SEC ticker), latest fiscal year of each figure Yahoo has, year end within 10 days");
        var map = ConceptMap.Load("us-gaap-concepts.json");
        var tallies = Pairs.ToDictionary(p => p.Yahoo, _ => new Tally());
        foreach (var stock in sample)
        {
            var cik = byTicker[SecUniverse.NormaliseTicker(stock.Symbol!)];
            var facts = await sec.GetTextAsync(SecSource.DataUrl($"api/xbrl/companyfacts/CIK{SecSource.Cik10(cik)}.json"), $"companyfacts/CIK{SecSource.Cik10(cik)}.json", false, cancellationToken);
            var reply = await yahoo.TimeseriesAsync(stock.Symbol!, "annual", YahooFigure.AnnualTypes(YahooFigure.All), false, null, cancellationToken);
            if (facts is null || !reply.Ok)
            {
                continue;
            }

            using var document = JsonDocument.Parse(facts);
            var series = YahooParsing.Series(reply.Body!, "annual");
            var root = document.RootElement.GetProperty("facts");
            foreach (var (yahooFigure, officialFigure) in Pairs)
            {
                Compare(tallies[yahooFigure], yahooFigure, series, series.Currency, officialFigure == "debt" ? DebtValues(root, map, series.Currency) : UsValues(root, map, officialFigure, series.Currency, out _), yahooFigure == "capex", series);
            }
        }

        PrintTallies(tallies);

        return true;
    }

    private static async Task<bool> EuropeAsync(YahooClient yahoo, List<StockResult> results, CancellationToken cancellationToken)
    {
        var europe = results.Where(r => r.Lei is not null && r.Group is "France" or "Spain" or "Netherlands" or "Italy" or "UK" or "Nordics").Take(20).ToList();
        Console.WriteLine($"\n== Yahoo vs ESEF (filings.xbrl.org by LEI): {europe.Count} European companies with a LEI (France, Spain, Netherlands, Italy, UK, Nordics; Germany and Switzerland are not on the site)");
        if (europe.Count == 0)
        {
            Console.WriteLine("NOT MEASURED: run 'lei' first (it writes each stock's LEI), or the sample has none.");

            return false;
        }

        using var xbrl = new SourceClient("xbrl-org", "Mottainai-market/1.0 (private family finance app)", 2);
        var map = ConceptMap.Load("ifrs-concepts.json");
        var tallies = Pairs.ToDictionary(p => p.Yahoo, _ => new Tally());
        var found = 0;
        foreach (var stock in europe)
        {
            var entity = await xbrl.GetTextAsync($"https://filings.xbrl.org/api/entities/{stock.Lei}?include=filings", $"entity/{stock.Lei}.json", false, cancellationToken);
            if (entity is null)
            {
                continue;
            }

            string? jsonUrl = null;
            DateOnly latest = default;
            using (var document = JsonDocument.Parse(entity))
            {
                if (!document.RootElement.TryGetProperty("included", out var included))
                {
                    continue;
                }

                foreach (var filing in included.EnumerateArray().Where(i => i.GetProperty("type").GetString() == "filing"))
                {
                    var attributes = filing.GetProperty("attributes");
                    if (attributes.TryGetProperty("json_url", out var url) && url.ValueKind == JsonValueKind.String && DateOnly.TryParse(attributes.GetProperty("period_end").GetString(), CultureInfo.InvariantCulture, out var end) && end > latest)
                    {
                        latest = end;
                        jsonUrl = url.GetString();
                    }
                }
            }

            if (jsonUrl is null)
            {
                continue;
            }

            var download = await xbrl.GetAsync(new Uri(new Uri("https://filings.xbrl.org"), jsonUrl).ToString(), $"reports/{stock.Lei}-{latest:yyyyMMdd}.json", false, cancellationToken);
            var reply = await yahoo.TimeseriesAsync(stock.Symbol!, "annual", YahooFigure.AnnualTypes(YahooFigure.All), false, null, cancellationToken);
            if (!download.Ok || !reply.Ok)
            {
                continue;
            }

            found++;
            using var stream = File.OpenRead(download.Path);
            using var report = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var parsed = XbrlJsonReader.Read(report.RootElement);
            var series = YahooParsing.Series(reply.Body!, "annual");
            foreach (var (yahooFigure, officialFigure) in Pairs)
            {
                Compare(tallies[yahooFigure], yahooFigure, series, parsed.Currency, EsefValues(parsed, map, officialFigure), yahooFigure == "capex", series);
            }
        }

        Console.WriteLine($"companies with an ESEF report found by LEI: {found}/{europe.Count}");
        if (found > 0)
        {
            PrintTallies(tallies);
        }

        return found > 0;
    }

    /// <summary>Values by period end for a figure, first candidate concept that has the period winning; the unit must be the report's currency (or shares).</summary>
    private static SortedDictionary<DateOnly, decimal> UsValues(JsonElement facts, ConceptMap map, string figure, string? currency, out bool otherUnit)
    {
        otherUnit = false;
        var values = new SortedDictionary<DateOnly, decimal>();
        var definition = map.Figures.FirstOrDefault(f => f.Figure == figure);
        if (definition is null)
        {
            return values;
        }

        var wantedUnit = definition.Unit == "shares" ? "shares" : currency;
        foreach (var candidate in definition.Candidates)
        {
            var colon = candidate.IndexOf(':', StringComparison.Ordinal);
            if (!facts.TryGetProperty(candidate[..colon], out var taxonomy) || !taxonomy.TryGetProperty(candidate[(colon + 1)..], out var concept) || !concept.TryGetProperty("units", out var units))
            {
                continue;
            }

            foreach (var unit in units.EnumerateObject())
            {
                if (unit.Name != wantedUnit)
                {
                    otherUnit = true;
                    continue;
                }

                foreach (var (end, value) in Annual(unit.Value, definition.Period == "instant"))
                {
                    values.TryAdd(end, value);
                }
            }
        }

        return values;
    }

    /// <summary>Annual values of one unit: a flow of 330 to 400 days or an instant, from an annual form; the latest filing wins when a year is stated more than once.</summary>
    private static IEnumerable<(DateOnly End, decimal Value)> Annual(JsonElement unit, bool instant)
    {
        var best = new Dictionary<DateOnly, (DateOnly Filed, decimal Value)>();
        foreach (var item in unit.EnumerateArray())
        {
            if (!DateOnly.TryParse(item.GetProperty("end").GetString(), CultureInfo.InvariantCulture, out var end) || !item.TryGetProperty("val", out var val) || val.ValueKind != JsonValueKind.Number
                || !(item.TryGetProperty("form", out var form) && (form.GetString() ?? string.Empty).StartsWith("10-K", StringComparison.Ordinal) || form.GetString() is { } f && (f.StartsWith("20-F", StringComparison.Ordinal) || f.StartsWith("40-F", StringComparison.Ordinal))))
            {
                continue;
            }

            if (!instant && !(item.TryGetProperty("start", out var start) && DateOnly.TryParse(start.GetString(), CultureInfo.InvariantCulture, out var startDate) && end.DayNumber - startDate.DayNumber is >= 330 and <= 400))
            {
                continue;
            }

            var filed = item.TryGetProperty("filed", out var fi) && DateOnly.TryParse(fi.GetString(), CultureInfo.InvariantCulture, out var filedDate) ? filedDate : DateOnly.MinValue;
            if (!best.TryGetValue(end, out var current) || filed >= current.Filed)
            {
                best[end] = (filed, val.TryGetDecimal(out var d) ? d : (decimal)val.GetDouble());
            }
        }

        return best.Select(b => (b.Key, b.Value.Value));
    }

    /// <summary>The SEC has no total debt tag: non-current plus current (the INV-3 recommendation).</summary>
    private static SortedDictionary<DateOnly, decimal> DebtValues(JsonElement facts, ConceptMap map, string? currency)
    {
        var noncurrent = UsValues(facts, map, "debtNoncurrent", currency, out _);
        var current = UsValues(facts, map, "debtCurrent", currency, out _);
        var total = new SortedDictionary<DateOnly, decimal>();
        foreach (var (end, value) in noncurrent)
        {
            total[end] = value + current.GetValueOrDefault(end);
        }

        return total;
    }

    private static SortedDictionary<DateOnly, decimal> EsefValues(EsefReport report, ConceptMap map, string figure)
    {
        var values = new SortedDictionary<DateOnly, decimal>();
        var names = figure == "debt" ? new[] { "debtNoncurrent", "debtCurrent" } : [figure];
        var parts = names.Select(name => map.Figures.FirstOrDefault(f => f.Figure == name)).Where(f => f is not null).ToList();
        foreach (var part in parts)
        {
            var partValues = new SortedDictionary<DateOnly, decimal>();
            var wantedUnit = part!.Unit == "shares" ? "shares" : report.Currency;
            foreach (var candidate in part.Candidates)
            {
                foreach (var (unit, facts) in report.Read(candidate).Where(r => string.Equals(r.Unit, wantedUnit, StringComparison.OrdinalIgnoreCase)))
                {
                    foreach (var fact in facts.Where(f => part.Period == "instant" ? f.Start is null : f.Days is >= 330 and <= 400))
                    {
                        partValues.TryAdd(fact.End, fact.Value);
                    }
                }
            }

            foreach (var (end, value) in partValues)
            {
                values[end] = values.GetValueOrDefault(end) + value;
            }
        }

        return values;
    }

    private static void Compare(Tally tally, string figure, SeriesResult yahoo, string? yahooCurrency, SortedDictionary<DateOnly, decimal> official, bool absolute, SeriesResult series)
    {
        if (!yahoo.Values.TryGetValue(figure, out var yahooValues) || official.Count == 0)
        {
            return;
        }

        // The latest fiscal year Yahoo states for this figure that the official source also states (year end within 10 days).
        foreach (var (date, value) in yahooValues.Reverse())
        {
            var match = official.Where(o => Math.Abs(o.Key.DayNumber - date.DayNumber) <= 10).Select(o => ((DateOnly Key, decimal Value)?)(o.Key, o.Value)).FirstOrDefault();
            if (match is not { } m)
            {
                continue;
            }

            var y = absolute ? Math.Abs(value) : value;
            var s = absolute ? Math.Abs(m.Value) : m.Value;
            if (s == 0)
            {
                continue;
            }

            tally.Comparable++;
            var difference = (y - s) / Math.Abs(s);
            if (Math.Abs(difference) <= Tolerance)
            {
                tally.Within++;
            }
            else if (difference > 0)
            {
                tally.YahooHigher++;
            }
            else
            {
                tally.YahooLower++;
            }

            if (figure == "totalDebt" && Math.Abs(difference) > Tolerance && series.Values.TryGetValue("leaseObligations", out var leases) && leases.TryGetValue(date, out var lease) && Math.Abs((y - lease - s) / s) <= Tolerance)
            {
                tally.ExplainedByLeases++;
            }

            return;
        }

        _ = yahooCurrency;
    }

    private static void PrintTallies(Dictionary<string, Tally> tallies)
    {
        Console.WriteLine($"{"figure",-20} {"comparable",10} {"within 2%",10} {"Yahoo higher",13} {"Yahoo lower",12} {"explained by leases",20}");
        foreach (var (figure, tally) in tallies)
        {
            Console.WriteLine($"{figure,-20} {tally.Comparable,10} {(tally.Comparable == 0 ? "n/a" : $"{100.0 * tally.Within / tally.Comparable:0}%"),10} {tally.YahooHigher,13} {tally.YahooLower,12} {(figure == "totalDebt" ? tally.ExplainedByLeases.ToString(CultureInfo.InvariantCulture) : "-"),20}");
        }
    }
}

using System.Globalization;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>Shares over many <see cref="CompanyScan"/>s of one population, printed the same way for the SEC (Q2, Q3) and for ESEF (Q7).</summary>
internal sealed class ScanAggregate(string label, ConceptMap map, int years = CompanyScan.Years)
{
    private static readonly string[] Headers = ["latest", "FY-1", "FY-2", "FY-3", "FY-4"];
    private readonly List<CompanyScan> _scans = [];

    public string Label { get; } = label;

    public int Count => _scans.Count;

    public void Add(CompanyScan scan) => _scans.Add(scan);

    private int Figure(string name) => map.Figures.FindIndex(f => f.Figure == name);

    private bool Has(CompanyScan scan, string figure, int year) => Figure(figure) is var f && f >= 0 && scan.Covered[f][year];

    private static string Pct(int count, int of) => of == 0 ? "  n/a " : string.Create(CultureInfo.InvariantCulture, $"{100.0 * count / of,5:0.0}%");

    public void Print(bool printCandidates)
    {
        var withData = _scans.Where(s => s.HasAnyAnnual).ToList();
        var long5 = withData.Where(s => s.YearsOfHistory >= years).ToList();
        Console.WriteLine($"\n---- {Label}: {_scans.Count} companies; {withData.Count} with at least one annual period; {long5.Count} with {years} fiscal years of data (the denominator of the all-{years} column)");
        Console.WriteLine($"figure                      {string.Join("  ", Headers.Take(years).Select(h => h.PadLeft(6)))}   all {years} (of {years}y history)  all {years} (of all)");
        for (var f = 0; f < map.Figures.Count; f++)
        {
            var cells = Enumerable.Range(0, years).Select(y => Pct(withData.Count(s => s.Covered[f][y]), withData.Count));
            Console.WriteLine($"{map.Figures[f].Figure,-26} {string.Join("  ", cells)}   {Pct(long5.Count(s => s.Covered[f].Take(years).All(x => x)), long5.Count),22}  {Pct(withData.Count(s => s.Covered[f].Take(years).All(x => x)), withData.Count),13}");
        }

        Console.WriteLine($"\nderived figures (needs every component)  latest   all {years} (of {years}y history)");
        foreach (var (name, parts) in Derived)
        {
            if (parts.Any(p => Figure(p[0]) < 0))
            {
                continue;
            }

            bool Ok(CompanyScan s, int y) => parts.All(group => group.Any(p => Has(s, p, y)));
            Console.WriteLine($"{name,-40} {Pct(withData.Count(s => Ok(s, 0)), withData.Count)}  {Pct(long5.Count(s => Enumerable.Range(0, years).All(y => Ok(s, y))), long5.Count),22}");
        }

        if (printCandidates)
        {
            Console.WriteLine("\ncandidates: share of companies for which the candidate covers the latest year / is the FIRST (highest priority) that does");
            for (var f = 0; f < map.Figures.Count; f++)
            {
                var parts = map.Figures[f].Candidates.Select((c, i) => $"{c.Split(':')[1]} {Pct(withData.Count(s => s.CandidateCoversLatest[f][i]), withData.Count).Trim()}/{Pct(withData.Count(s => s.FirstCandidate[f] == i), withData.Count).Trim()}");
                var none = withData.Count(s => s.FirstCandidate[f] < 0);
                Console.WriteLine($"  {map.Figures[f].Figure}: {string.Join(" | ", parts)} | none {Pct(none, withData.Count).Trim()}");
            }
        }
    }

    // Each derived figure is a list of alternatives per needed part: a part is covered when ANY listed figure is.
    private static readonly (string Name, string[][] Parts)[] Derived =
    [
        ("EBITDA (operating income + D&A)", [["operatingIncome"], ["depreciationAmortization"]]),
        ("free cash flow (operating CF - capex)", [["operatingCashFlow"], ["capex"]]),
        ("net debt (any debt figure, cash)", [["debtTotal", "debtNoncurrent", "debtCurrent"], ["cash"]]),
        ("net debt / EBITDA inputs (all of the above)", [["debtTotal", "debtNoncurrent", "debtCurrent"], ["cash"], ["operatingIncome"], ["depreciationAmortization"]]),
        ("quality A: operating income / total assets", [["operatingIncome"], ["totalAssets"]]),
        ("quality B: operating cash flow / total assets", [["operatingCashFlow"], ["totalAssets"]]),
        ("quality C: gross profit / total assets", [["grossProfit"], ["totalAssets"]]),
        ("dilution (diluted or outstanding shares)", [["dilutedShares", "sharesOutstanding"]]),
        ("payout (dividends paid, FCF inputs)", [["dividendsPaid"], ["operatingCashFlow"], ["capex"]]),
    ];

    public void PrintTraps()
    {
        var withData = _scans.Where(s => s.HasAnyAnnual).ToList();
        var periods = withData.Sum(s => s.Periods);
        Console.WriteLine($"\ntraps over {withData.Count} companies ({periods} anchor periods: revenue, net income, total assets):");
        Console.WriteLine($"  non-calendar fiscal year (latest year does not end in December): {Pct(withData.Count(s => s.NonCalendarYear), withData.Count).Trim()}");
        Console.WriteLine($"  52/53-week style years (the year-end date drifts by a few days): {Pct(withData.Count(s => s.Has5253WeekYears), withData.Count).Trim()}");
        Console.WriteLine($"  same period stated in more than one filing: {Pct(withData.Sum(s => s.PeriodsInSeveralFilings), periods).Trim()} of periods");
        Console.WriteLine($"  same period with different values (restated): {Pct(withData.Sum(s => s.PeriodsRestated), periods).Trim()} of periods; companies with at least one: {Pct(withData.Count(s => s.PeriodsRestated > 0), withData.Count).Trim()}");
        Console.WriteLine($"  value known the day after the first filing differs from today's value (point in time matters): {Pct(withData.Sum(s => s.PeriodsWherePointInTimeMatters), periods).Trim()} of periods");
        Console.WriteLine($"  facts with no filed date: {_scans.Sum(s => s.FactsWithoutFiled)} of {_scans.Sum(s => s.Facts)}");
        Console.WriteLine($"  annual facts whose fy differs from the calendar year of the period end: {Pct(withData.Sum(s => s.AnnualFactsWithForeignFy), withData.Sum(s => s.AnnualFacts)).Trim()} (fy is the filing's, not the period's)");
        Console.WriteLine($"  a 10-K/20-F carrying a short (quarterly) period tagged FY: {Pct(withData.Count(s => s.AnnualFormHasShortPeriod), withData.Count).Trim()} of companies");
        Console.WriteLine($"  report us-gaap only {Pct(_scans.Count(s => s.HasUsGaap && !s.HasIfrs), _scans.Count).Trim()}, ifrs-full only {Pct(_scans.Count(s => s.HasIfrs && !s.HasUsGaap), _scans.Count).Trim()}, both {Pct(_scans.Count(s => s.HasIfrs && s.HasUsGaap), _scans.Count).Trim()}, neither {Pct(_scans.Count(s => !s.HasIfrs && !s.HasUsGaap), _scans.Count).Trim()}");
        for (var f = 0; f < map.Figures.Count; f++)
        {
            var other = withData.Where(s => s.OtherUnits[f].Count > 0).ToList();
            if (other.Count > 0 && map.Figures[f].Unit is not null)
            {
                Console.WriteLine($"  {map.Figures[f].Figure}: reported in a unit other than {map.Figures[f].Unit} by {Pct(other.Count, withData.Count).Trim()} (e.g. {string.Join(", ", other.SelectMany(s => s.OtherUnits[f]).GroupBy(x => x).OrderByDescending(g => g.Count()).Take(4).Select(g => g.Key))})");
            }
        }
    }
}

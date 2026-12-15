namespace Mottainai.Web.Application.Market.Official;

/// <summary>
/// Turns a company's SEC facts into its fiscal years, every version of each as it was known after each annual filing (INV-5, decisions 2 to 4). The year is counted by the end date and the length of
/// the period, never by <c>fy</c>/<c>fp</c>, which describe the filing; quarterly facts inside a 10-K, and anything not filed on an annual form, are ignored. Pure: the same facts always give the same versions.
/// </summary>
public static class OfficialYearsBuilder
{
    public const int MaxYears = 10;

    private const int FlowMinDays = 330;
    private const int FlowMaxDays = 400;
    private const int FlowEndDrift = FiscalYears.DriftDays;
    private const int InstantWindowDays = 45;

    private static readonly string[] Anchors = [FundamentalFigures.TotalAssets, FundamentalFigures.Revenue, FundamentalFigures.NetIncome, FundamentalFigures.OperatingIncome];

    /// <summary>The form every ESEF report carries (the registers list annual reports only).</summary>
    public const string EsefForm = "ESEF";

    public static bool IsAnnualForm(string form) =>
        form.StartsWith("10-K", StringComparison.OrdinalIgnoreCase) || form.StartsWith("20-F", StringComparison.OrdinalIgnoreCase) || form.StartsWith("40-F", StringComparison.OrdinalIgnoreCase)
        || string.Equals(form, EsefForm, StringComparison.Ordinal);

    public static OfficialAccounts Build(CompanyFacts facts, ConceptMap map, FxTable fx, int maxYears = MaxYears)
    {
        var annual = facts.ByConcept.ToDictionary(c => c.Key, c => c.Value.Where(f => IsAnnualForm(f.Form)).ToList(), StringComparer.Ordinal);
        var publicFloat = ReadPublicFloat(annual, map);

        var yearEnds = YearEnds(annual, map).OrderByDescending(y => y.Key).Take(maxYears).ToDictionary(y => y.Key, y => y.Value);
        if (yearEnds.Count == 0)
        {
            return new OfficialAccounts([], publicFloat, facts.HasIfrs && !facts.HasUsGaap);
        }

        // Every fact assigned to its fiscal year once, so each snapshot reads only the facts of its year.
        var buckets = new Dictionary<string, Dictionary<int, List<OfficialFact>>>(StringComparer.Ordinal);
        foreach (var figure in map.Figures.Where(f => !f.IsLatest))
        {
            foreach (var candidate in figure.Candidates)
            {
                if (buckets.ContainsKey(candidate.Concept) || !annual.TryGetValue(candidate.Concept, out var list))
                {
                    continue;
                }

                var perYear = new Dictionary<int, List<OfficialFact>>();
                foreach (var fact in list)
                {
                    if (FiscalYearOf(fact, figure.IsFlow, yearEnds) is { } fy)
                    {
                        (perYear.TryGetValue(fy, out var bucket) ? bucket : perYear[fy] = []).Add(fact);
                    }
                }

                buckets[candidate.Concept] = perYear;
            }
        }

        // Filings in the order they became public; each touches only the years it states.
        var filings = buckets.Values.SelectMany(b => b).SelectMany(y => y.Value.Select(f => (Year: y.Key, Fact: f)))
            .GroupBy(x => x.Fact.Key)
            .OrderBy(g => g.Key, PointInTime.KeyComparer)
            .Select(g => (Key: g.Key, g.First().Fact.Form, g.First().Fact.DateBasis, Years: g.Select(x => x.Year).Distinct().Order().ToList()))
            .ToList();

        var versions = new List<OfficialYearVersion>();
        var last = new Dictionary<int, OfficialYearVersion>();
        foreach (var (key, form, dateBasis, years) in filings)
        {
            foreach (var fy in years)
            {
                var snapshot = Snapshot(fy, yearEnds[fy], key, form, dateBasis, buckets, map, fx);
                if (snapshot is null || (last.TryGetValue(fy, out var previous) && Same(previous, snapshot)))
                {
                    continue;
                }

                versions.Add(snapshot);
                last[fy] = snapshot;
            }
        }

        return new OfficialAccounts([.. versions.OrderBy(v => v.FiscalYear).ThenBy(v => (v.FiledOn, v.Accession), PointInTime.KeyComparer)], publicFloat, versions.Count == 0 && facts.HasIfrs && !facts.HasUsGaap);
    }

    /// <summary>The end date of each fiscal year: the latest end among the annual-length flows, one per fiscal year number.</summary>
    private static Dictionary<int, DateOnly> YearEnds(Dictionary<string, List<OfficialFact>> annual, ConceptMap map)
    {
        var ends = map.Figures.Where(f => f.IsFlow).SelectMany(f => f.Candidates)
            .SelectMany(c => annual.TryGetValue(c.Concept, out var list) ? list : [])
            .Where(f => f.Days is >= FlowMinDays and <= FlowMaxDays)
            .Select(f => f.End)
            .Distinct();

        return ends.GroupBy(FiscalYears.Of).ToDictionary(g => g.Key, g => g.Max());
    }

    private static int? FiscalYearOf(OfficialFact fact, bool flow, Dictionary<int, DateOnly> yearEnds)
    {
        if (flow && fact.Days is not (>= FlowMinDays and <= FlowMaxDays))
        {
            return null;
        }

        if (!flow && fact.Start is not null)
        {
            return null;
        }

        var window = flow ? FlowEndDrift : InstantWindowDays;
        int? best = null;
        var bestDistance = int.MaxValue;
        foreach (var (fy, end) in yearEnds)
        {
            var distance = Math.Abs(end.DayNumber - fact.End.DayNumber);
            if (distance <= window && distance < bestDistance)
            {
                (best, bestDistance) = (fy, distance);
            }
        }

        return best;
    }

    private static OfficialYearVersion? Snapshot(int fiscalYear, DateOnly periodEnd, (DateOnly Filed, string Accession) known, string form, string dateBasis, Dictionary<string, Dictionary<int, List<OfficialFact>>> buckets, ConceptMap map, FxTable fx)
    {
        var currency = CurrencyOf(fiscalYear, known, buckets, map);
        var notes = new Dictionary<string, FigureNote>(StringComparer.Ordinal);
        var values = new Dictionary<string, decimal>(StringComparer.Ordinal);

        Picked? Pick(string figureName)
        {
            var figure = map.Figure(figureName);
            foreach (var candidate in figure.Candidates)
            {
                if (PickFrom(candidate, figure, fiscalYear, periodEnd, known, currency, buckets, fx) is { } picked)
                {
                    return picked;
                }
            }

            return null;
        }

        void Put(string name, decimal? value, string? concept, string? unit, params string[] flags)
        {
            if (value is null)
            {
                return;
            }

            values[name] = value.Value;
            notes[name] = new FigureNote(concept, unit, [.. flags.Where(f => f.Length > 0).Distinct(StringComparer.Ordinal)]);
        }

        void PutPicked(string name, Picked? picked, params string[] extra)
        {
            if (picked is not null)
            {
                Put(name, picked.Value, picked.Concept, picked.Unit, [.. picked.Flags, .. extra]);
            }
        }

        foreach (var name in new[]
        {
            FundamentalFigures.Revenue, FundamentalFigures.GrossProfit, FundamentalFigures.OperatingIncome, FundamentalFigures.NetIncome, FundamentalFigures.EpsDiluted,
            FundamentalFigures.OperatingCashFlow, FundamentalFigures.Capex, FundamentalFigures.Cash, FundamentalFigures.DilutedShares, FundamentalFigures.SharesOutstanding,
            FundamentalFigures.TotalAssets, FundamentalFigures.Equity, FundamentalFigures.InterestExpense, FundamentalFigures.DepreciationAmortization, FundamentalFigures.DividendsPaid,
            FundamentalFigures.PretaxIncome, FundamentalFigures.IncomeTaxExpense,
        })
        {
            PutPicked(name, Pick(name));
        }

        AddFallbacks(map, fiscalYear, Pick, values, notes, Put);

        // EBITDA and free cash flow are derived, and say so.
        if (values.TryGetValue(FundamentalFigures.OperatingIncome, out var operating) && values.TryGetValue(FundamentalFigures.DepreciationAmortization, out var da))
        {
            Put(FundamentalFigures.Ebitda, operating + da, null, null, [.. notes[FundamentalFigures.DepreciationAmortization].Flags.Where(f => f == "depreciation-only"), "derived"]);
        }

        if (values.TryGetValue(FundamentalFigures.OperatingCashFlow, out var ocf) && values.TryGetValue(FundamentalFigures.Capex, out var capex))
        {
            Put(FundamentalFigures.FreeCashFlow, ocf - Math.Abs(capex), null, null, "derived");
        }

        // A missing dividends figure is zero only when the cash-flow statement is there to say nothing was paid.
        if (!values.ContainsKey(FundamentalFigures.DividendsPaid) && values.ContainsKey(FundamentalFigures.OperatingCashFlow))
        {
            Put(FundamentalFigures.DividendsPaid, 0m, null, null, "inferred");
        }

        var includesLeases = Debt(Pick, values, Put);
        if (PickLeases(Pick) is { } leases)
        {
            Put(FundamentalFigures.LeaseObligations, leases.Value, leases.Concept, leases.Unit, [.. leases.Flags, "derived"]);
        }

        if (values.TryGetValue(FundamentalFigures.TotalDebt, out var debt) && values.TryGetValue(FundamentalFigures.Cash, out var cash))
        {
            Put(FundamentalFigures.NetDebt, debt - cash, null, null, "derived");
        }

        // Keep what fits the column it is stored in; a value beyond it is a unit error, not a company.
        foreach (var name in values.Keys.ToList())
        {
            var rounded = Math.Round(values[name], FundamentalFigures.ScaleOf(name), MidpointRounding.AwayFromZero);
            if (Math.Abs(rounded) > FundamentalFigures.MaxMagnitude)
            {
                values.Remove(name);
                notes.Remove(name);
            }
            else
            {
                values[name] = rounded;
            }
        }

        return values.Count == 0 ? null : new OfficialYearVersion(fiscalYear, periodEnd, currency, values, includesLeases, known.Filed, known.Accession, form, notes, dateBasis);
    }

    /// <summary>
    /// What IFRS filers need beyond the direct tags (only where the map names the pieces): operating income as profit before tax plus finance costs when no operating result is tagged (flagged
    /// <c>fallback</c>; it keeps finance income inside, which the notes say), and a share count as net income of the owners over diluted EPS when none is tagged (<c>derived</c>). From the year IFRS 18
    /// takes effect the operating result is defined differently, so it carries <c>ifrs18-break</c>.
    /// </summary>
    private static void AddFallbacks(ConceptMap map, int fiscalYear, Func<string, Picked?> pick, Dictionary<string, decimal> values, Dictionary<string, FigureNote> notes, Action<string, decimal?, string?, string?, string[]> put)
    {
        if (!values.ContainsKey(FundamentalFigures.OperatingIncome) && map.Has("profitBeforeTax") && map.Has("financeCosts")
            && pick("profitBeforeTax") is { } beforeTax && pick("financeCosts") is { } financeCosts)
        {
            put(FundamentalFigures.OperatingIncome, beforeTax.Value + Math.Abs(financeCosts.Value), null, null, ["fallback", "derived"]);
        }

        if (!values.ContainsKey(FundamentalFigures.DilutedShares) && map.Has("netIncomeOwners") && values.TryGetValue(FundamentalFigures.EpsDiluted, out var eps) && eps != 0m
            && (pick("netIncomeOwners")?.Value ?? (values.TryGetValue(FundamentalFigures.NetIncome, out var netIncome) ? netIncome : (decimal?)null)) is { } income && income / eps > 0m)
        {
            put(FundamentalFigures.DilutedShares, income / eps, null, null, ["derived", "net-income-over-eps"]);
        }

        if (map.Ifrs18BreakFrom is { } from && fiscalYear >= from && values.ContainsKey(FundamentalFigures.OperatingIncome))
        {
            var note = notes[FundamentalFigures.OperatingIncome];
            notes[FundamentalFigures.OperatingIncome] = note with { Flags = [.. note.Flags, "ifrs18-break"] };
        }
    }

    /// <summary>
    /// Debt has no standard total tag: non-current plus current, where current is the reported total current debt or the current part of long-term debt plus short-term borrowings (leases stay apart).
    /// With no component, a total tag; with nothing at all, zero only when the balance sheet is present (total assets), flagged as inferred. Returns whether the debt includes leases.
    /// </summary>
    private static bool Debt(Func<string, Picked?> pick, Dictionary<string, decimal> values, Action<string, decimal?, string?, string?, string[]> put)
    {
        var noncurrent = pick("debtNoncurrent");
        var currentTotal = pick("debtCurrentTotal");
        var part = pick("debtCurrentPart");
        var borrowings = pick("shortTermBorrowings");
        var current = currentTotal is not null ? currentTotal.Value : part is null && borrowings is null ? (decimal?)null : (part?.Value ?? 0m) + (borrowings?.Value ?? 0m);
        if (noncurrent is not null || current is not null)
        {
            put(FundamentalFigures.TotalDebt, (noncurrent?.Value ?? 0m) + (current ?? 0m), null, null, ["sum-of-components"]);

            return false;
        }

        if (pick("debtTotalFallback") is { } total)
        {
            put(FundamentalFigures.TotalDebt, total.Value, total.Concept, total.Unit, [.. total.Flags, "total-tag"]);

            return false;
        }

        if (pick("debtWithLeasesFallback") is { } withLeases)
        {
            put(FundamentalFigures.TotalDebt, withLeases.Value, withLeases.Concept, withLeases.Unit, [.. withLeases.Flags, "total-tag", "includes-leases"]);

            return true;
        }

        if (values.ContainsKey(FundamentalFigures.TotalAssets))
        {
            put(FundamentalFigures.TotalDebt, 0m, null, null, ["inferred"]);
        }

        return false;
    }

    private static Picked? PickLeases(Func<string, Picked?> pick)
    {
        var operating = pick("operatingLeaseLiability");
        var finance = pick("financeLeaseLiability");
        if (operating is null && finance is null)
        {
            return null;
        }

        var first = operating ?? finance!;

        return new Picked((operating?.Value ?? 0m) + (finance?.Value ?? 0m), operating is not null && finance is not null ? null : first.Concept, first.Unit, []);
    }

    /// <summary>The currency of a year's accounts: the unit of the first anchor figure (total assets, revenue, net income, operating income) the filing states in money, else of any other money figure; US dollars when it states none.</summary>
    private static string CurrencyOf(int fiscalYear, (DateOnly Filed, string Accession) known, Dictionary<string, Dictionary<int, List<OfficialFact>>> buckets, ConceptMap map)
    {
        // The anchors first; then any other money figure the filing states, so a report with no balance sheet or income statement total still has the currency it was written in.
        foreach (var anchor in Anchors.Concat(map.Figures.Where(f => !f.IsShares && !f.IsPerShare && !f.IsLatest).Select(f => f.Figure)).Distinct(StringComparer.Ordinal))
        {
            foreach (var candidate in map.Figure(anchor).Candidates)
            {
                if (buckets.TryGetValue(candidate.Concept, out var perYear) && perYear.TryGetValue(fiscalYear, out var facts))
                {
                    var unit = facts.Where(f => PointInTime.Compare(f.Key, known) <= 0 && IsMoney(f.Unit)).OrderByDescending(f => f.End).Select(f => f.Unit).FirstOrDefault();
                    if (unit is not null)
                    {
                        return unit;
                    }
                }
            }
        }

        return "USD";
    }

    private static Picked? PickFrom(ConceptCandidate candidate, ConceptFigure figure, int fiscalYear, DateOnly periodEnd, (DateOnly Filed, string Accession) known, string currency, Dictionary<string, Dictionary<int, List<OfficialFact>>> buckets, FxTable fx)
    {
        if (!buckets.TryGetValue(candidate.Concept, out var perYear) || !perYear.TryGetValue(fiscalYear, out var facts))
        {
            return null;
        }

        // The value known after this filing, per concept, unit and period; then the one that fits the figure, in the year's currency first.
        var known1 = facts.GroupBy(f => (f.Unit, f.Start, f.End)).Select(g => PointInTime.ValueKnownOn(g, known)).Where(f => f is not null).Select(f => f!).ToList();
        foreach (var fact in known1.Where(f => Fits(f.Unit, figure)).OrderByDescending(f => f.Unit == UnitIn(figure, currency)).ThenByDescending(f => f.End).ThenByDescending(f => f.Days ?? 0))
        {
            if (figure.IsShares || fact.Unit == UnitIn(figure, currency))
            {
                return new Picked(fact.Value, candidate.Concept, fact.Unit, candidate.Flag is null ? [] : [candidate.Flag]);
            }

            var from = figure.IsPerShare ? fact.Unit[..^"/shares".Length] : fact.Unit;
            if (fx.Convert(fact.Value, from, currency, periodEnd) is { } converted)
            {
                return new Picked(converted, candidate.Concept, fact.Unit, [.. candidate.Flag is null ? [] : new[] { candidate.Flag }, "converted"]);
            }
        }

        return null;
    }

    private static string UnitIn(ConceptFigure figure, string currency) => figure.IsShares ? "shares" : figure.IsPerShare ? $"{currency}/shares" : currency;

    private static bool Fits(string unit, ConceptFigure figure) =>
        figure.IsShares ? unit == "shares" : figure.IsPerShare ? unit.EndsWith("/shares", StringComparison.Ordinal) && unit.Length > "/shares".Length : IsMoney(unit);

    private static bool IsMoney(string unit) => unit != "shares" && unit != "pure" && !unit.Contains('/', StringComparison.Ordinal) && unit.Length == 3;

    private static bool Same(OfficialYearVersion a, OfficialYearVersion b) =>
        a.PeriodEnd == b.PeriodEnd && a.Currency == b.Currency && a.DebtIncludesLeases == b.DebtIncludesLeases
        && a.Figures.Count == b.Figures.Count && a.Figures.All(f => b.Figures.TryGetValue(f.Key, out var value) && value == f.Value);

    private static PublicFloat? ReadPublicFloat(Dictionary<string, List<OfficialFact>> annual, ConceptMap map)
    {
        var figure = map.Figure("publicFloat");
        foreach (var candidate in figure.Candidates)
        {
            if (annual.TryGetValue(candidate.Concept, out var list) && list.Where(f => f.Value > 0 && IsMoney(f.Unit)).OrderByDescending(f => f.End).ThenByDescending(f => f.Filed).FirstOrDefault() is { } fact)
            {
                return new PublicFloat(fact.Value, fact.Unit, fact.End);
            }
        }

        return null;
    }

    private sealed record Picked(decimal Value, string? Concept, string? Unit, IReadOnlyList<string> Flags);
}

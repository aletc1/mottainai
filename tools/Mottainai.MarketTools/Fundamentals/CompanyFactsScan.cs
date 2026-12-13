using System.Globalization;
using System.Text.Json;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// Reads one company's <c>companyfacts</c> (SEC) against a concept map. Fiscal years are counted by the <b>end date and the length of the period</b>, never by <c>fy</c>/<c>fp</c>, which describe the
/// filing: a 10-K states its two or three prior years under the same <c>fy</c>. A year is a flow of 330 to 400 days (52/53-week years included) or an instant within 45 days of the year end.
/// </summary>
internal static class CompanyFactsScan
{
    private static readonly string[] Anchors = ["revenue", "netIncome", "totalAssets"];

    public static CompanyScan Scan(JsonElement root, ConceptMap map)
    {
        var scan = NewScan(map);
        if (!root.TryGetProperty("facts", out var facts))
        {
            return scan;
        }

        scan.HasUsGaap = facts.TryGetProperty("us-gaap", out _);
        scan.HasIfrs = facts.TryGetProperty("ifrs-full", out _);

        return ScanCore(map, scan, candidate => Read(facts, candidate, scan));
    }

    public static CompanyScan NewScan(ConceptMap map) => new()
    {
        Covered = [.. map.Figures.Select(_ => new bool[CompanyScan.Years])],
        CandidateCoversLatest = [.. map.Figures.Select(f => new bool[f.Candidates.Count])],
        FirstCandidate = [.. map.Figures.Select(_ => -1)],
        OtherUnits = [.. map.Figures.Select(_ => new HashSet<string>(StringComparer.Ordinal))],
    };

    /// <summary>The same reading for any source of facts (SEC companyfacts, an ESEF xBRL-JSON): <paramref name="read"/> gives the facts of one candidate concept by unit.</summary>
    public static CompanyScan ScanCore(ConceptMap map, CompanyScan scan, Func<string, List<(string Unit, List<FactEntry> Facts)>> read)
    {
        // Everything the figures need, read once.
        var loaded = new List<List<(string Unit, List<FactEntry> Facts)>[]>();
        for (var f = 0; f < map.Figures.Count; f++)
        {
            var figure = map.Figures[f];
            var perCandidate = new List<(string Unit, List<FactEntry> Facts)>[figure.Candidates.Count];
            for (var c = 0; c < figure.Candidates.Count; c++)
            {
                perCandidate[c] = read(figure.Candidates[c]);
            }

            loaded.Add(perCandidate);
        }

        var ends = loaded.SelectMany(l => l).SelectMany(l => l).SelectMany(u => u.Facts).Where(x => x.IsAnnualForm && x.Days is >= 330 and <= 400).Select(x => x.End).ToList();
        if (ends.Count == 0)
        {
            return scan;
        }

        scan.HasAnyAnnual = true;
        var latest = ends.Max();
        scan.LatestAnnualEnd = latest;
        scan.NonCalendarYear = latest.Month != 12 || latest.Day < 25;
        // A 52/53-week year ends on the same weekday, so its end date drifts by a few days from year to year; a calendar year never does (and a 364-day span alone proves nothing: 1 January to 31 December is 364).
        var anchor = new DateOnly(2001, Math.Min(latest.Month, 12), latest.Month == 2 && latest.Day == 29 ? 28 : latest.Day).DayOfYear;
        scan.Has5253WeekYears = ends.Distinct().Any(e =>
        {
            var day = new DateOnly(2001, e.Month, e.Month == 2 && e.Day == 29 ? 28 : e.Day).DayOfYear;
            var distance = Math.Abs(day - anchor);
            distance = Math.Min(distance, 365 - distance);

            return distance is > 0 and <= 10;
        });
        var annualFacts = loaded.SelectMany(l => l).SelectMany(l => l).SelectMany(u => u.Facts).Where(x => x.Days is >= 330 and <= 400).ToList();
        scan.AnnualFacts = annualFacts.Count;
        scan.AnnualFactsWithForeignFy = annualFacts.Count(x => x.Fy is { } fy && fy != x.End.Year);
        scan.AnnualFormHasShortPeriod = loaded.SelectMany(l => l).SelectMany(l => l).SelectMany(u => u.Facts).Any(x => x.IsAnnualForm && x.Days is > 0 and < 330 && string.Equals(x.Fp, "FY", StringComparison.Ordinal));

        for (var f = 0; f < map.Figures.Count; f++)
        {
            var figure = map.Figures[f];
            var instant = figure.Period == "instant";
            for (var c = 0; c < figure.Candidates.Count; c++)
            {
                foreach (var (unit, entries) in loaded[f][c])
                {
                    var expected = figure.Unit is null || unit == figure.Unit || (figure.Unit == "USD/shares" && unit.EndsWith("/shares", StringComparison.Ordinal) && unit.StartsWith("USD", StringComparison.Ordinal));
                    var annual = entries.Where(x => instant ? x.Start is null : x.Days is >= 330 and <= 400).ToList();
                    if (annual.Count > 0 && !expected && figure.Unit is not null)
                    {
                        scan.OtherUnits[f].Add(unit);
                    }

                    if (!expected && figure.Unit is not null)
                    {
                        continue;
                    }

                    foreach (var entry in annual)
                    {
                        var distance = latest.DayNumber - entry.End.DayNumber;
                        var year = (int)Math.Round(distance / 365.25);
                        if (year is < 0 or >= CompanyScan.Years || Math.Abs(distance - (year * 365.25)) > 45)
                        {
                            continue;
                        }

                        scan.Covered[f][year] = true;
                        if (year == 0)
                        {
                            scan.CandidateCoversLatest[f][c] = true;
                            if (scan.FirstCandidate[f] < 0 || c < scan.FirstCandidate[f])
                            {
                                scan.FirstCandidate[f] = c;
                            }
                        }
                    }
                }
            }
        }

        scan.YearsOfHistory = Enumerable.Range(0, CompanyScan.Years).Count(y => Enumerable.Range(0, map.Figures.Count).Any(f => scan.Covered[f][y]));
        CountPeriodTraps(scan, map, loaded);

        return scan;
    }

    private static void CountPeriodTraps(CompanyScan scan, ConceptMap map, List<List<(string Unit, List<FactEntry> Facts)>[]> loaded)
    {
        foreach (var anchor in Anchors)
        {
            var f = map.Figures.FindIndex(x => x.Figure == anchor);
            if (f < 0 || scan.FirstCandidate[f] < 0)
            {
                continue;
            }

            var figure = map.Figures[f];
            var entries = loaded[f][scan.FirstCandidate[f]].Where(u => figure.Unit is null || u.Unit == figure.Unit).SelectMany(u => u.Facts)
                .Where(x => figure.Period == "instant" ? x.Start is null : x.Days is >= 330 and <= 400).ToList();
            foreach (var period in entries.GroupBy(x => (x.Start, x.End)))
            {
                scan.Periods++;
                var accessions = period.Select(x => x.Accession).Distinct().Count();
                if (accessions > 1)
                {
                    scan.PeriodsInSeveralFilings++;
                    if (period.Select(x => x.Value).Distinct().Count() > 1)
                    {
                        scan.PeriodsRestated++;
                    }

                    var first = period.Where(x => x.Filed is not null).OrderBy(x => x.Filed).FirstOrDefault();
                    if (first?.Filed is { } filed)
                    {
                        var known = PointInTime.ValueKnownOn(period, period.Key.Start ?? default, period.Key.End, filed.AddDays(1)) ?? (period.Key.Start is null ? PointInTime.ValueKnownOnInstant(period, period.Key.End, filed.AddDays(1)) : null);
                        var current = period.Where(x => x.Filed is not null).OrderByDescending(x => x.Filed).First();
                        if (known is not null && known.Value != current.Value)
                        {
                            scan.PeriodsWherePointInTimeMatters++;
                        }
                    }
                }
            }
        }
    }

    private static List<(string Unit, List<FactEntry> Facts)> Read(JsonElement facts, string candidate, CompanyScan scan)
    {
        var result = new List<(string Unit, List<FactEntry> Facts)>();
        var colon = candidate.IndexOf(':', StringComparison.Ordinal);
        if (!facts.TryGetProperty(candidate[..colon], out var taxonomy) || !taxonomy.TryGetProperty(candidate[(colon + 1)..], out var concept) || !concept.TryGetProperty("units", out var units))
        {
            return result;
        }

        foreach (var unit in units.EnumerateObject())
        {
            var list = new List<FactEntry>();
            foreach (var item in unit.Value.EnumerateArray())
            {
                scan.Facts++;
                if (!item.TryGetProperty("end", out var end) || !DateOnly.TryParse(end.GetString(), CultureInfo.InvariantCulture, out var endDate) || !item.TryGetProperty("val", out var value) || value.ValueKind != JsonValueKind.Number)
                {
                    continue;
                }

                DateOnly? start = item.TryGetProperty("start", out var s) && DateOnly.TryParse(s.GetString(), CultureInfo.InvariantCulture, out var startDate) ? startDate : null;
                DateOnly? filed = item.TryGetProperty("filed", out var fi) && DateOnly.TryParse(fi.GetString(), CultureInfo.InvariantCulture, out var filedDate) ? filedDate : null;
                if (filed is null)
                {
                    scan.FactsWithoutFiled++;
                }

                list.Add(new FactEntry(
                    start,
                    endDate,
                    value.TryGetDecimal(out var d) ? d : (decimal)value.GetDouble(),
                    item.TryGetProperty("accn", out var a) ? a.GetString() ?? string.Empty : string.Empty,
                    item.TryGetProperty("form", out var form) ? form.GetString() ?? string.Empty : string.Empty,
                    item.TryGetProperty("fp", out var fp) ? fp.GetString() : null,
                    item.TryGetProperty("fy", out var fy) && fy.ValueKind == JsonValueKind.Number ? fy.GetInt32() : null,
                    filed));
            }

            result.Add((unit.Name, list));
        }

        return result;
    }
}

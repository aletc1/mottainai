using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.Web.Application.Market;

namespace Mottainai.MarketTools.Fundamentals;

/// <summary>
/// Q4, Q5 and (the US half of) Q13. The universe is every ticker the SEC lists on a US exchange (<c>company_tickers_exchange.json</c>), joined to <c>submissions</c> for its SIC,
/// entity type and annual-report filings. Everything it keeps is local; the console prints counts and shares.
/// </summary>
internal static partial class SecUniverse
{
    public static readonly string[] AnnualForms = ["10-K", "10-K405", "10-KT", "20-F", "40-F", "10-K/A", "20-F/A", "40-F/A"];
    private static readonly string[] FundForms = ["N-CSR", "N-CSRS", "N-PORT", "497", "485BPOS", "497K", "N-CEN", "24F-2NT"];
    private static readonly string[] UsExchanges = ["Nasdaq", "NYSE", "CBOE"];

    public static string UniversePath() => Path.Combine(ToolHost.DataFolder(), "fundamentals", "sec-universe.json");

    public static async Task<int> RunAsync(string[] args, IServiceProvider services, SourceClient sec, CancellationToken cancellationToken)
    {
        var refresh = args.Contains("--refresh");
        var companies = await BuildAsync(sec, refresh, cancellationToken);
        if (companies is null)
        {
            return 1;
        }

        var listed = companies.Where(c => UsExchanges.Contains(c.Exchange)).ToList();
        Console.WriteLine($"\n== Universe (Q4, Q5). Sample: every ticker the SEC lists on Nasdaq, NYSE or CBOE (a census, not a sample). Cut-off for 'recent annual report': 18 months before today.");
        Console.WriteLine($"registrants on a US exchange: {listed.Count}; with a submissions record: {listed.Count(c => c.EntityType is not null)}");
        PrintIndustry(listed);
        PrintKinds(listed);

        var explorer = await ExplorerUniverse.LoadAsync(services, resolve: !args.Contains("--no-figi"), cancellationToken);
        await PrintExplorerLinkAsync(listed, explorer, services, cancellationToken);

        return 0;
    }

    public static async Task<List<SecCompany>?> BuildAsync(SourceClient sec, bool refresh, CancellationToken cancellationToken)
    {
        var path = UniversePath();
        if (!refresh && File.Exists(path))
        {
            return JsonSerializer.Deserialize<List<SecCompany>>(await File.ReadAllTextAsync(path, cancellationToken));
        }

        var tickers = await sec.GetAsync(SecSource.TickersUrl, "company_tickers_exchange.json", refresh, cancellationToken);
        if (!tickers.Ok)
        {
            Console.Error.WriteLine($"company_tickers_exchange.json: not available (HTTP {tickers.Status}).");

            return null;
        }

        var listed = new Dictionary<long, SecCompany>();
        using (var document = JsonDocument.Parse(await File.ReadAllTextAsync(tickers.Path, cancellationToken)))
        {
            var fields = document.RootElement.GetProperty("fields").EnumerateArray().Select(f => f.GetString()!).ToList();
            var (iCik, iName, iTicker, iExchange) = (fields.IndexOf("cik"), fields.IndexOf("name"), fields.IndexOf("ticker"), fields.IndexOf("exchange"));
            foreach (var row in document.RootElement.GetProperty("data").EnumerateArray())
            {
                var cik = row[iCik].GetInt64();
                if (!listed.TryGetValue(cik, out var company))
                {
                    listed[cik] = company = new SecCompany { Cik = cik, Name = row[iName].GetString() ?? string.Empty, Exchange = row[iExchange].GetString() ?? string.Empty };
                }

                if (row[iTicker].GetString() is { } ticker)
                {
                    company.Tickers.Add(ticker);
                }
            }
        }

        var head = await sec.HeadAsync(SecSource.SubmissionsZipUrl, cancellationToken);
        Console.WriteLine($"submissions.zip: HTTP {head.Status}, {FormatBytes(head.Length)}, accepts ranges: {head.AcceptsRanges}");
        var stopwatch = Stopwatch.StartNew();
        var zip = await sec.GetAsync(SecSource.SubmissionsZipUrl, "submissions.zip", refresh, cancellationToken);
        if (!zip.Ok)
        {
            Console.Error.WriteLine($"submissions.zip: not available (HTTP {zip.Status}).");

            return null;
        }

        Console.WriteLine($"submissions.zip: {FormatBytes(zip.Bytes)} downloaded in {zip.Elapsed.TotalSeconds:0}s (cache: {zip.FromCache}); reading it…");
        stopwatch.Restart();
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-18));
        using (var archive = ZipFile.OpenRead(zip.Path))
        {
            foreach (var entry in archive.Entries)
            {
                if (!entry.Name.StartsWith("CIK", StringComparison.Ordinal) || entry.Name.Contains("-submissions-", StringComparison.Ordinal) || entry.Name.Length != 18)
                {
                    continue;
                }

                if (!long.TryParse(entry.Name.AsSpan(3, 10), NumberStyles.None, CultureInfo.InvariantCulture, out var cik) || !listed.TryGetValue(cik, out var company))
                {
                    continue;
                }

                await using var stream = entry.Open();
                using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
                Fill(company, document.RootElement, cutoff);
            }
        }

        var result = listed.Values.OrderBy(c => c.Cik).ToList();
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(result), cancellationToken);
        Console.WriteLine($"submissions scanned in {stopwatch.Elapsed.TotalSeconds:0}s; peak working set {PeakMemory.Mebibytes} MiB");

        return result;
    }

    private static void Fill(SecCompany company, JsonElement root, DateOnly cutoff)
    {
        company.Sic = root.TryGetProperty("sic", out var sic) && sic.ValueKind == JsonValueKind.String && sic.GetString() is { Length: > 0 } s ? s : null;
        company.EntityType = root.TryGetProperty("entityType", out var type) && type.ValueKind == JsonValueKind.String ? type.GetString() : "(none)";
        if (!root.TryGetProperty("filings", out var filings) || !filings.TryGetProperty("recent", out var recent))
        {
            return;
        }

        var forms = recent.GetProperty("form").EnumerateArray().Select(f => f.GetString() ?? string.Empty).ToList();
        var filed = recent.GetProperty("filingDate").EnumerateArray().Select(f => f.GetString() ?? string.Empty).ToList();
        var report = recent.GetProperty("reportDate").EnumerateArray().Select(f => f.GetString()).ToList();
        var accession = recent.GetProperty("accessionNumber").EnumerateArray().Select(f => f.GetString() ?? string.Empty).ToList();
        var primary = recent.GetProperty("primaryDocument").EnumerateArray().Select(f => f.GetString()).ToList();
        for (var i = 0; i < forms.Count; i++)
        {
            if (AnnualForms.Contains(forms[i], StringComparer.Ordinal))
            {
                company.AnnualFilings.Add(new SecAnnualFiling(forms[i], filed[i], report[i]));
                if (company.PrimaryDocument is null && !forms[i].EndsWith("/A", StringComparison.Ordinal))
                {
                    (company.PrimaryDocument, company.PrimaryAccession, company.PrimaryForm) = (primary[i], accession[i], forms[i]);
                }
            }
            else if (FundForms.Contains(forms[i], StringComparer.Ordinal))
            {
                company.FundForms = true;
            }
        }

        company.HasRecentAnnual = company.AnnualFilings.Any(f => DateOnly.TryParse(f.Filed, CultureInfo.InvariantCulture, out var date) && date >= cutoff);
    }

    /// <summary>The kind of entity behind a ticker, from its form, its filings and its SIC. Preferred shares, warrants, units and rights are recognised by ticker suffix.</summary>
    public static string Kind(SecCompany company, string ticker)
    {
        if (SuffixPattern().IsMatch(ticker))
        {
            return "non-common-listing";
        }

        if (company.FundForms || company.Sic is "6221" or "6726" || company.EntityType is "investment" or "fund")
        {
            return "fund-or-trust";
        }

        if (company.Sic is "6770")
        {
            return "blank-check";
        }

        return company.HasRecentAnnual ? "operating-company" : "no-recent-annual-report";
    }

    [GeneratedRegex(@"(-P[A-Z]?$|-WT[A-Z]?$|-W[A-Z]?$|-U$|-UN$|-R$|-RT$|\.WS$|\.U$|\.RT$)")]
    private static partial Regex SuffixPattern();

    private static void PrintIndustry(List<SecCompany> listed)
    {
        var map = SicMap.Load();
        var withSic = listed.Count(c => c.Sic is not null);
        var withSicNonZero = listed.Count(c => c.Sic is not null && c.Sic != "0000");
        Console.WriteLine($"\nQ4  sic present: {Pct(withSic, listed.Count)} ({withSic}/{listed.Count}); non-zero: {Pct(withSicNonZero, listed.Count)}");
        var operating = listed.Where(c => c.HasRecentAnnual).ToList();
        var opSic = operating.Count(c => c.Sic is not null && c.Sic != "0000");
        Console.WriteLine($"    among operating registrants with a recent annual report ({operating.Count}): sic present {Pct(opSic, operating.Count)}");
        var mapped = operating.Where(c => c.Sic is not null).Select(c => (Company: c, Industry: map.Industry(c.Sic!))).ToList();
        Console.WriteLine($"    draft sic-map: maps {Pct(mapped.Count(m => m.Industry is not null), mapped.Count)} of them; unmapped SIC codes: {string.Join(", ", mapped.Where(m => m.Industry is null).Select(m => m.Company.Sic).GroupBy(x => x).OrderByDescending(g => g.Count()).Take(12).Select(g => $"{g.Key}x{g.Count()}"))}");
        var taxonomy = Drafts.Read<Taxonomy>("taxonomy.json");
        var funnel = mapped.Where(m => m.Industry is not null).GroupBy(m => taxonomy.Funnel(m.Industry!)).ToDictionary(g => g.Key, g => g.Count());
        Console.WriteLine($"    funnel treatment of the {operating.Count} operating registrants: {string.Join(", ", funnel.OrderBy(f => f.Key).Select(f => $"{f.Key}={f.Value}"))}; unmapped={mapped.Count(m => m.Industry is null)}");
        Console.WriteLine("    sectors: " + string.Join(", ", mapped.Where(m => m.Industry is not null).GroupBy(m => taxonomy.SectorOf(m.Industry!)).OrderByDescending(g => g.Count()).Select(g => $"{g.Key}={g.Count()}")));
        var banks = operating.Count(c => c.Sic is "6021" or "6022" or "6029" or "6035" or "6036");
        var insurers = operating.Count(c => c.Sic is not null && c.Sic.Length == 4 && int.TryParse(c.Sic, CultureInfo.InvariantCulture, out var s) && s is >= 6300 and <= 6411);
        Console.WriteLine($"    banks (SIC 602x, 603x): {banks}; insurers (SIC 63xx, 64xx): {insurers}; REITs (SIC 6798): {operating.Count(c => c.Sic == "6798")}; other financial 61xx/62xx/67xx: {operating.Count(c => c.Sic is { } s && (s.StartsWith("61", StringComparison.Ordinal) || s.StartsWith("62", StringComparison.Ordinal) || s.StartsWith("67", StringComparison.Ordinal)) && s != "6798")}");
    }

    private static void PrintKinds(List<SecCompany> listed)
    {
        var rows = listed.SelectMany(c => c.Tickers.Select(t => (Company: c, Ticker: t))).ToList();
        Console.WriteLine($"\nQ5  tickers on a US exchange: {rows.Count} (distinct CIKs {listed.Count})");
        foreach (var group in rows.GroupBy(r => Kind(r.Company, r.Ticker)).OrderByDescending(g => g.Count()))
        {
            Console.WriteLine($"    {group.Key,-26} {group.Count(),6} tickers  {group.Select(g => g.Company.Cik).Distinct().Count(),6} CIKs");
        }

        Console.WriteLine("    entityType values: " + string.Join(", ", listed.GroupBy(c => c.EntityType ?? "(no record)").OrderByDescending(g => g.Count()).Select(g => $"{g.Key}={g.Count()}")));
        var operating = listed.Where(c => c.HasRecentAnnual && c.Tickers.Any(t => Kind(c, t) == "operating-company")).ToList();
        Console.WriteLine($"    operating companies with a recent annual report, common listing: {operating.Count} CIKs; by form: {string.Join(", ", operating.GroupBy(c => c.PrimaryForm ?? "?").Select(g => $"{g.Key}={g.Count()}"))}");
        Console.WriteLine($"    CIKs with more than one ticker (share classes, preferred, warrants): {listed.Count(c => c.Tickers.Count > 1)}");
    }

    private static async Task PrintExplorerLinkAsync(List<SecCompany> listed, IReadOnlyList<ExplorerStock> explorer, IServiceProvider services, CancellationToken cancellationToken)
    {
        var byTicker = new Dictionary<string, SecCompany>(StringComparer.OrdinalIgnoreCase);
        foreach (var company in listed)
        {
            foreach (var ticker in company.Tickers)
            {
                byTicker.TryAdd(NormaliseTicker(ticker), company);
            }
        }

        var resolved = explorer.Where(e => e.Resolved).ToList();
        var withUs = resolved.Where(e => e.UsTickers.Count > 0).ToList();
        var matched = withUs.Select(e => (Stock: e, Company: e.UsTickers.Select(t => byTicker.GetValueOrDefault(NormaliseTicker(t))).FirstOrDefault(c => c is not null))).ToList();
        Console.WriteLine($"\nQ5/Q13  explorer stocks (Xetra CS + seed stocks): {explorer.Count}; resolved by OpenFIGI: {resolved.Count}; with a US listing: {withUs.Count}");
        Console.WriteLine($"    of those with a US listing, linked to a SEC CIK through the ticker: {Pct(matched.Count(m => m.Company is not null), withUs.Count)} ({matched.Count(m => m.Company is not null)}/{withUs.Count})");
        Console.WriteLine($"    unlinked: {matched.Count(m => m.Company is null)}; of the linked, with a recent annual report: {matched.Count(m => m.Company?.HasRecentAnnual == true)}");
        var usIsins = explorer.Where(e => e.Country == "US").ToList();
        var usLinked = usIsins.Count(e => matched.Any(m => m.Stock.Isin == e.Isin && m.Company is not null));
        Console.WriteLine($"    explorer stocks whose ISIN starts with US: {usIsins.Count}, linked: {Pct(usLinked, usIsins.Count)}");

        var linkedCiks = matched.Where(m => m.Company is not null).Select(m => m.Company!.Cik).ToHashSet();
        var sicMap = SicMap.Load();
        var taxonomy = Drafts.Read<Taxonomy>("taxonomy.json");
        var universe = listed.Where(c => UsExchanges.Contains(c.Exchange) && c.HasRecentAnnual && c.Tickers.Any(t => Kind(c, t) == "operating-company" && !FinancialByDraft(c, sicMap, taxonomy))).ToList();
        var universeAll = listed.Where(c => c.HasRecentAnnual && c.Tickers.Any(t => Kind(c, t) == "operating-company")).ToList();
        var missing = universeAll.Where(c => !linkedCiks.Contains(c.Cik)).ToList();
        Console.WriteLine($"\nQ13 US: companies with a recent annual report and a common listing: {universeAll.Count} (of which non-financial by the draft SIC map: {universe.Count}); in the explorer: {universeAll.Count - missing.Count}; MISSING from the explorer: {missing.Count} ({Pct(missing.Count, universeAll.Count)})");
        Console.WriteLine($"    missing by exchange: {string.Join(", ", missing.GroupBy(c => c.Exchange).Select(g => $"{g.Key}={g.Count()}"))}");

        var sample = Sampling.Draw(missing, 50, c => c.Cik.ToString(CultureInfo.InvariantCulture));
        var symbols = sample.Select(c => NormaliseTicker(c.Tickers.First(t => Kind(c, t) == "operating-company"))).ToList();
        try
        {
            var quotes = (await services.GetRequiredService<IMarketDataProvider>().GetQuotesAsync(symbols, cancellationToken)).Select(q => q.Symbol).ToHashSet(StringComparer.OrdinalIgnoreCase);
            Console.WriteLine($"    sample of {sample.Count} missing companies (seeded draw): the SEC ticker works as a Yahoo symbol with a quote for {Pct(symbols.Count(quotes.Contains), symbols.Count)} ({symbols.Count(quotes.Contains)}/{symbols.Count})");
        }
        catch (MarketSourceException ex)
        {
            Console.WriteLine($"    Yahoo quote check NOT MEASURED ({ex.Code})");
        }
    }

    private static bool FinancialByDraft(SecCompany company, SicMap map, Taxonomy taxonomy) =>
        company.Sic is not null && map.Industry(company.Sic) is { } industry && taxonomy.Funnel(industry) != "included";

    public static string NormaliseTicker(string ticker) => ticker.Replace('/', '-').Replace('.', '-').ToUpperInvariant();

    public static string Pct(int count, int of) => of == 0 ? "n/a" : $"{100.0 * count / of:0.0}%";

    public static string FormatBytes(long? bytes) => bytes is null ? "unknown size" : bytes >= 1 << 30 ? $"{bytes / (double)(1 << 30):0.00} GiB" : $"{bytes / (double)(1 << 20):0.0} MiB";
}

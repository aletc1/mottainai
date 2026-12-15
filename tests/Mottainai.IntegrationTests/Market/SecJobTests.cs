using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;

namespace Mottainai.IntegrationTests.Market;

/// <summary>The nightly SEC run end to end against the real database and an invented SEC (INV-5): the bootstrap, the week's pass, resuming, and what is never stored or logged.</summary>
public class SecJobTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Night = new(2026, 12, 14, 2, 5, 0, TimeSpan.Zero);
    private const string Aaa = "0000000001";
    private const string Blank = "0000000002";
    private const string Berk = "0000000003";
    private const string Unlinked = "0000000004";

    private static DateOnly D(int year, int month, int day) => new(year, month, day);

    private static CompanyFacts Facts(decimal revenue2024 = 1180m, bool restated = false, bool publicFloat = false)
    {
        var builder = new Dictionary<string, List<OfficialFact>>(StringComparer.Ordinal);

        void Flow(string concept, DateOnly end, decimal value, string accession, DateOnly filed)
        {
            if (!builder.TryGetValue(concept, out var list))
            {
                builder[concept] = list = [];
            }

            list.Add(new OfficialFact(end.AddDays(-364), end, value, "USD", accession, "10-K", filed));
        }

        void Instant(string concept, DateOnly end, decimal value, string accession, DateOnly filed)
        {
            if (!builder.TryGetValue(concept, out var list))
            {
                builder[concept] = list = [];
            }

            list.Add(new OfficialFact(null, end, value, "USD", accession, "10-K", filed));
        }

        Flow("us-gaap:Revenues", D(2023, 12, 31), 1000m, "0000000001-24-000001", D(2024, 2, 20));
        Flow("us-gaap:Revenues", D(2024, 12, 31), revenue2024, "0000000001-25-000001", D(2025, 2, 20));
        Flow("us-gaap:Revenues", D(2025, 12, 31), 1300m, "0000000001-26-000010", D(2026, 2, 20));
        if (restated)
        {
            // The 2025 10-K restated 2024: the first value stays as what was known before.
            Flow("us-gaap:Revenues", D(2024, 12, 31), 1165m, "0000000001-26-000010", D(2026, 2, 20));
        }

        foreach (var year in new[] { 2023, 2024, 2025 })
        {
            Instant("us-gaap:Assets", D(year, 12, 31), 5000m + year, year == 2025 ? "0000000001-26-000010" : $"0000000001-{year - 1999}-000001", D(year + 1, 2, 20));
        }

        if (publicFloat)
        {
            Instant("dei:EntityPublicFloat", D(2025, 6, 30), 8_000m, "0000000001-26-000010", D(2026, 2, 20));
        }

        return new CompanyFacts(builder.ToDictionary(b => b.Key, b => (IReadOnlyList<OfficialFact>)b.Value), true, false);
    }

    private static SecSubmission Submission(string cik, string name, string sic, string ticker, params (string Accession, DateOnly Filed)[] annual) =>
        new(cik, name, sic, "operating", [ticker], ["Nasdaq"], [.. annual.Select(a => new SecFilingRef(a.Accession, "10-K", a.Filed, a.Filed.AddMonths(-2), $"{ticker.ToLowerInvariant()}-10k.htm"))]);

    private static string TenK() =>
        "<html><body><div>Table of contents</div><div>Item 1. Business</div><div>Item 1A. Risk Factors</div><div>Item 7. Management's Discussion</div>"
        + $"<div>PART I</div><div>Item 1. Business</div><p>{string.Concat(Enumerable.Repeat("The invented company makes invented things and sells them. ", 60))}</p>"
        + $"<div>Item 1A. Risk Factors</div><p>{string.Concat(Enumerable.Repeat("An invented risk could hurt the invented company badly. ", 80))}</p>"
        + $"<div>Item 1B. Unresolved Staff Comments</div><p>None.</p><div>Item 7. Management's Discussion and Analysis</div><p>{string.Concat(Enumerable.Repeat("Invented revenue moved for invented reasons this year. ", 70))}</p>"
        + "<div>Item 8. Financial Statements</div></body></html>";

    private static async Task<(Guid Aaa, Guid BerkA, Guid BerkB)> SeedAsync(MarketHarness harness)
    {
        var aaa = await harness.AddInstrumentAsync("US0000000001", "AAA", null, isin: "US0000000001");
        var berkA = await harness.AddInstrumentAsync("US0000000002", "BRK-A", null, isin: "US0000000002");
        var berkB = await harness.AddInstrumentAsync("US0000000003", "BRK-B", null, isin: "US0000000003");
        await using (var db = harness.NewContext())
        {
            foreach (var instrument in await db.MarketInstruments.ToListAsync(TestContext.Current.CancellationToken))
            {
                instrument.Region = HomeRegion.US;
            }

            db.FxRates.Add(new FxRate { RateDate = D(2026, 12, 11), Currency = "USD", EurRate = 1.25m, Source = "ECB" });
            db.FxRates.Add(new FxRate { RateDate = D(2025, 6, 30), Currency = "USD", EurRate = 1.25m, Source = "ECB" });
            db.FxRates.Add(new FxRate { RateDate = D(2025, 12, 31), Currency = "USD", EurRate = 1.25m, Source = "ECB" });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var sec = harness.Sec;
        sec.Tickers.AddRange(
        [
            new SecTicker(Aaa, "Aaa Inc", "AAA", "Nasdaq"),
            new SecTicker(Blank, "Blank Check Acquisition", "BLNK", "Nasdaq"),
            new SecTicker(Berk, "Berk Holdings", "BRK.A", "NYSE"),
            new SecTicker(Berk, "Berk Holdings", "BRK/B", "NYSE"),
            new SecTicker(Unlinked, "Unlisted Corp", "UNL", "Nasdaq"),
            new SecTicker("0000000005", "Over The Counter", "OTC1", "OTC"),
        ]);
        sec.Submissions[Aaa] = Submission(Aaa, "Aaa Inc", "3571", "AAA", ("0000000001-26-000010", D(2026, 2, 20)), ("0000000001-25-000001", D(2025, 2, 20)));
        sec.Submissions[Blank] = Submission(Blank, "Blank Check Acquisition", "6770", "BLNK", ("0000000002-26-000001", D(2026, 3, 1)));
        sec.Submissions[Berk] = Submission(Berk, "Berk Holdings", "6331", "BRK-A", ("0000000003-26-000001", D(2026, 2, 28)));
        sec.Submissions[Unlinked] = Submission(Unlinked, "Unlisted Corp", "7372", "UNL", ("0000000004-26-000001", D(2026, 3, 2)));
        sec.Facts[Aaa] = Facts();
        sec.Facts[Berk] = Facts();
        sec.Facts[Unlinked] = Facts(publicFloat: true);
        foreach (var accession in new[] { "0000000001-26-000010", "0000000001-25-000001", "0000000003-26-000001", "0000000004-26-000001" })
        {
            sec.Documents[accession] = TenK();
        }

        return (aaa, berkA, berkB);
    }

    private static async Task RunAsync(MarketHarness harness)
    {
        await harness.Refresh.QueueAsync(MarketRunKind.Sec, "*", TestContext.Current.CancellationToken);
        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ATwentyFFiler_ReportingInIfrs_GetsItsYearsFromTheIfrsMap_NotPendingAnyMore()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        await SeedAsync(harness);
        const string foreign = "0000000007";
        harness.Sec.Tickers.Add(new SecTicker(foreign, "Foreign Plc", "FRN", "NYSE"));
        harness.Sec.Submissions[foreign] = new SecSubmission(foreign, "Foreign Plc", "3674", "operating", ["FRN"], ["NYSE"], [new SecFilingRef("0000000007-26-000001", "20-F", D(2026, 3, 20), D(2025, 12, 31), "frn-20f.htm")]);
        var facts = new Dictionary<string, List<OfficialFact>>(StringComparer.Ordinal);
        foreach (var year in new[] { 2023, 2024, 2025 })
        {
            var accession = $"0000000007-{year - 1999}-000001";
            var filed = D(year + 1, 3, 20);
            facts["ifrs-full:Revenue"] = [.. facts.GetValueOrDefault("ifrs-full:Revenue") ?? [], new OfficialFact(D(year, 1, 1), D(year, 12, 31), 100m * (year - 2022), "EUR", accession, "20-F", filed)];
            facts["ifrs-full:Assets"] = [.. facts.GetValueOrDefault("ifrs-full:Assets") ?? [], new OfficialFact(null, D(year, 12, 31), 900m, "EUR", accession, "20-F", filed)];
        }

        harness.Sec.Facts[foreign] = new CompanyFacts(facts.ToDictionary(f => f.Key, f => (IReadOnlyList<OfficialFact>)f.Value, StringComparer.Ordinal), false, true);

        await RunAsync(harness);

        await using var read = harness.NewContext();
        var company = await read.OfficialCompanies.SingleAsync(c => c.Identifier == foreign, TestContext.Current.CancellationToken);
        company.PendingIfrsMap.ShouldBeFalse();
        var years = await read.FundamentalYears.Where(y => y.CompanyId == company.Id && y.SupersededAt == null).OrderBy(y => y.FiscalYear).ToListAsync(TestContext.Current.CancellationToken);
        years.Select(y => (y.FiscalYear, y.Revenue, y.Currency, y.Form)).ShouldBe([(2023, 100m, "EUR", "20-F"), (2024, 200m, "EUR", "20-F"), (2025, 300m, "EUR", "20-F")]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheLogsOfTheRun_CarryCountsAndCodesOnly()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        await SeedAsync(harness);

        await RunAsync(harness);

        harness.Logs.Entries.ShouldNotBeEmpty();
        // No CIK, company name, ticker line, figure, document name or sentence of a report: those are the SEC's data, and the contact is a secret.
        string[] never = [Aaa, Berk, Unlinked, "Aaa Inc", "Berk Holdings", "Unlisted Corp", "BRK-A", "aaa-10k.htm", "1300", "1180", "invented things", "invented company", "e2e@example"];
        foreach (var entry in harness.Logs.Entries)
        {
            foreach (var word in never)
            {
                entry.ShouldNotContain(word, Case.Insensitive);
            }
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheBootstrap_StoresCompaniesVersionsLinksSectorAndText_AndARepeatAddsNothing()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        var (aaa, berkA, berkB) = await SeedAsync(harness);

        await RunAsync(harness);

        await using var read = harness.NewContext();
        var run = await read.MarketRefreshRuns.SingleAsync(r => r.Kind == MarketRunKind.Sec, TestContext.Current.CancellationToken);
        run.Status.ShouldBe(MarketRunStatus.Succeeded, run.ErrorCode);

        // The OTC listing is not a US exchange; the rest is stored, and only operating companies with an annual report and a common listing are in the universe.
        var companies = await read.OfficialCompanies.ToListAsync(TestContext.Current.CancellationToken);
        companies.Select(c => c.Identifier).Order().ShouldBe([Aaa, Blank, Berk, Unlinked]);
        companies.Where(c => c.InUniverse).Select(c => c.Identifier).Order().ShouldBe([Aaa, Berk, Unlinked]);
        companies.Single(c => c.Identifier == Berk).Tickers.ShouldBe(["BRK-A", "BRK-B"]);

        var company = companies.Single(c => c.Identifier == Aaa);
        var years = await read.FundamentalYears.Where(y => y.CompanyId == company.Id).ToListAsync(TestContext.Current.CancellationToken);
        years.Where(y => y.SupersededAt == null).Select(y => y.FiscalYear).Order().ShouldBe([2023, 2024, 2025]);
        years.ShouldAllBe(y => y.Source == "sec" && y.InstrumentId == null && y.FiledOn != null && y.Accession != null && y.Form == "10-K" && y.DateBasis == "filed");
        years.Single(y => y.FiscalYear == 2025).Revenue.ShouldBe(1300m);
        years.Single(y => y.FiscalYear == 2025).FigureNotes.ShouldNotBeNull().ShouldContain("totalDebt");

        // Share classes of one company tie to one company; the stock ties by ticker, and an unknown company stays unranked.
        var instruments = await read.MarketInstruments.ToDictionaryAsync(i => i.Id, TestContext.Current.CancellationToken);
        instruments[aaa].OfficialCompanyId.ShouldBe(company.Id);
        instruments[aaa].OfficialLinkOrigin.ShouldBe(OfficialLinkOrigin.Ticker);
        instruments[berkA].OfficialCompanyId.ShouldBe(companies.Single(c => c.Identifier == Berk).Id);
        instruments[berkB].OfficialCompanyId.ShouldBe(instruments[berkA].OfficialCompanyId);
        companies.Single(c => c.Identifier == Unlinked).SizeBasis.ShouldBe("public-float");
        companies.Single(c => c.Identifier == Unlinked).SizeEur.ShouldBe(6_400m);

        // Classified from the SIC code, with its origin.
        var classification = await read.InstrumentClassifications.SingleAsync(c => c.InstrumentId == aaa, TestContext.Current.CancellationToken);
        (classification.SectorKey, classification.Origin, classification.SourceLabel).ShouldBe(("technology", ClassificationOrigin.Sic, "SIC 3571"));

        // The text of the latest two 10-Ks of linked companies, cut into the three Items; an unlinked company has none.
        var filings = await read.OfficialFilings.Where(f => f.CompanyId == company.Id).ToListAsync(TestContext.Current.CancellationToken);
        filings.Count.ShouldBe(2);
        var sections = await read.FilingSections.Where(s => filings.Select(f => f.Id).Contains(s.FilingId)).ToListAsync(TestContext.Current.CancellationToken);
        sections.Select(s => s.Key).Distinct().Order().ShouldBe(["item-1", "item-1a", "item-7"]);
        var unlinkedId = companies.Single(c => c.Identifier == Unlinked).Id;
        (await read.OfficialFilings.AnyAsync(f => f.CompanyId == unlinkedId, TestContext.Current.CancellationToken)).ShouldBeFalse();

        var state = await read.OfficialSourceStates.SingleAsync(TestContext.Current.CancellationToken);
        state.BulkReadAt.ShouldNotBeNull();
        var rowCount = await read.FundamentalYears.CountAsync(TestContext.Current.CancellationToken);
        var filingCount = await read.OfficialFilings.CountAsync(TestContext.Current.CancellationToken);

        // A second night: nothing is due, nothing is asked of the facts, nothing is added.
        harness.Sec.Calls.Clear();
        harness.Clock.Now = Night.AddDays(1);
        await RunAsync(harness);

        harness.Sec.Calls.ShouldNotContain("bulk");
        harness.Sec.Calls.ShouldNotContain(c => c.StartsWith("facts:", StringComparison.Ordinal));
        await using var again = harness.NewContext();
        (await again.FundamentalYears.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(rowCount);
        (await again.OfficialFilings.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(filingCount);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARestatedYear_KeepsItsFirstVersion_AndTheWeeksPassAddsTheNewOne()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        await SeedAsync(harness);
        await RunAsync(harness);

        // Three weeks later the company files an amendment that restates 2024; the index names it a week and more after.
        harness.Clock.Now = Night.AddDays(21);
        harness.Sec.Facts[Aaa] = Facts(restated: true);
        harness.Sec.Index[D(2026, 12, 21)] = [new SecIndexEntry("10-K/A", Aaa, D(2026, 12, 21)), new SecIndexEntry("10-Q", Berk, D(2026, 12, 21))];
        harness.Sec.Calls.Clear();

        await RunAsync(harness);

        harness.Sec.Calls.ShouldContain($"facts:{Aaa}");
        harness.Sec.Calls.ShouldNotContain($"facts:{Berk}"); // a quarterly report does not change annual accounts
        await using var read = harness.NewContext();
        var company = await read.OfficialCompanies.SingleAsync(c => c.Identifier == Aaa, TestContext.Current.CancellationToken);
        var year = (await read.FundamentalYears.Where(y => y.CompanyId == company.Id && y.FiscalYear == 2024).ToListAsync(TestContext.Current.CancellationToken)).OrderBy(y => y.FiledOn).ToList();
        year.Select(y => (y.Revenue, y.FiledOn, Current: y.SupersededAt == null)).ShouldBe([(1180m, D(2025, 2, 20), false), (1165m, D(2026, 2, 20), true)]);
        (await read.OfficialSourceStates.SingleAsync(TestContext.Current.CancellationToken)).IndexThrough.ShouldBe(D(2026, 12, 28));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ABulkPassTheBudgetCutShort_ResumesNextNight_WithoutReadingACompanyTwice()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night, configure: o => o.Sec.RunTimeBudget = TimeSpan.FromMinutes(10));
        await SeedAsync(harness);
        var seen = 0;
        harness.Sec.OnBulkEntry = _ =>
        {
            if (++seen == 2)
            {
                harness.Clock.Now = harness.Clock.Now.AddMinutes(11);
            }
        };

        await RunAsync(harness);

        await using (var read = harness.NewContext())
        {
            var state = await read.OfficialSourceStates.SingleAsync(TestContext.Current.CancellationToken);
            (state.BulkStartedAt, state.BulkReadAt).ShouldBe((Night, null));
            (await read.OfficialCompanies.CountAsync(c => c.FactsFetchedAt != null, TestContext.Current.CancellationToken)).ShouldBe(1);
        }

        harness.Sec.OnBulkEntry = null;
        harness.Clock.Now = Night.AddDays(1);
        harness.Sec.Calls.Clear();
        await RunAsync(harness);

        await using var done = harness.NewContext();
        (await done.OfficialSourceStates.SingleAsync(TestContext.Current.CancellationToken)).BulkReadAt.ShouldNotBeNull();
        (await done.OfficialCompanies.CountAsync(c => c.FactsFetchedAt != null, TestContext.Current.CancellationToken)).ShouldBe(3);
        // Each company-year has one row: the first company was not stored twice.
        (await done.FundamentalYears.GroupBy(y => new { y.CompanyId, y.FiscalYear }).CountAsync(g => g.Count() > 1, TestContext.Current.CancellationToken)).ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task WithoutTheContact_APersonsRunSaysNotConfigured_AndNothingIsStored()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        await SeedAsync(harness);
        harness.Sec.IsConfigured = false;

        await RunAsync(harness);

        await using var read = harness.NewContext();
        var run = await read.MarketRefreshRuns.SingleAsync(r => r.Kind == MarketRunKind.Sec, TestContext.Current.CancellationToken);
        (run.Status, run.ErrorCode).ShouldBe((MarketRunStatus.Failed, "not-configured"));
        (await read.OfficialCompanies.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(0);
        harness.Sec.Calls.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheLogsOfTheRun_CarryCountsOnly()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        await SeedAsync(harness);

        await RunAsync(harness);

        harness.Logs.Entries.ShouldNotBeEmpty();
        harness.Logs.Entries.ShouldAllBe(e => !e.Contains("Berk Holdings", StringComparison.Ordinal) && !e.Contains(Aaa, StringComparison.Ordinal) && !e.Contains("BRK", StringComparison.Ordinal)
            && !e.Contains("invented", StringComparison.OrdinalIgnoreCase) && !e.Contains("1300", StringComparison.Ordinal));
    }
}

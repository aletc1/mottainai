using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Market.Official;
using Mottainai.Web.Domain.Market;
using static Mottainai.IntegrationTests.Market.FakeEsef;

namespace Mottainai.IntegrationTests.Market;

/// <summary>The nightly run of the European register end to end against the real database and an invented register (INV-5 part B): the index walk, the tie by LEI, the reports read oldest first, and what is never stored or logged.</summary>
public class EsefJobTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Night = new(2026, 12, 15, 3, 10, 0, TimeSpan.Zero);
    private const string LeiA = "AAAAAAAAAAAAAAAAAA01";
    private const string LeiB = "BBBBBBBBBBBBBBBBBB02";

    private static DateTimeOffset At(int year, int month, int day) => new(year, month, day, 10, 0, 0, TimeSpan.Zero);

    private static EsefIndexEntry Entry(string id, string lei, string name, string country, int periodYear, DateTimeOffset added, DateTimeOffset? published) =>
        new(id, lei, name, country, new DateOnly(periodYear, 12, 31), added, published, $"/{lei}/{periodYear}-12-31/ESEF/{country}/0/{id}.json", $"/{lei}/{periodYear}-12-31/ESEF/{country}/0/{id}.html");

    private static string Html(string text) => $"<html><body><h1>Note</h1><p>{text}</p></body></html>";

    private static async Task<Guid> SeedAsync(MarketHarness harness)
    {
        var instrument = await harness.AddInstrumentAsync("ES0000000001", "ACME.MC", "XMAD", isin: "ES0000000001");
        await using (var db = harness.NewContext())
        {
            var stock = await db.MarketInstruments.SingleAsync(i => i.Id == instrument, TestContext.Current.CancellationToken);
            (stock.Region, stock.IssuerLei) = (HomeRegion.Europe, LeiA.ToLowerInvariant());
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var esef = harness.Esef;
        esef.Index.AddRange(
        [
            Entry("1001", LeiA, "Acme Energia SA", "ES", 2023, At(2024, 3, 5), At(2024, 3, 1)),
            Entry("1002", LeiA, "Acme Energia SA", "ES", 2024, At(2025, 3, 5), At(2025, 3, 1)),
            Entry("1003", LeiA, "Acme Energia SA", "ES", 2025, At(2026, 9, 1), null),
            Entry("2001", LeiB, "Beta Sarl", "FR", 2025, At(2026, 5, 2), At(2026, 4, 30)),
        ]);
        esef.Reports["1001"] = new Spec([new Year(2023, 100m, 10m, 1_000m), new Year(2022, 90m, 9m, 950m)]);
        esef.Reports["1002"] = new Spec([new Year(2024, 120m, 12m, 1_100m), new Year(2023, 100m, 10m, 1_000m)], new() { ["activities"] = Html("Acme sells invented energy."), ["risk-management"] = Html("Invented price risk.") });
        // The 2025 report states 2024 again with another revenue: a restatement, known from the day the register added it.
        esef.Reports["1003"] = new Spec([new Year(2025, 140m, 14m, 1_200m), new Year(2024, 118m, 12m, 1_100m)], new() { ["activities"] = Html("Acme sells invented energy and more."), ["segments"] = Html("Two invented segments.") });
        esef.Reports["2001"] = new Spec([new Year(2025, 300m, 30m, 2_000m), new Year(2024, 280m, 28m, 1_900m)], new() { ["activities"] = Html("Beta sells invented wine.") });

        return instrument;
    }

    private static async Task RunAsync(MarketHarness harness)
    {
        await harness.Refresh.QueueAsync(MarketRunKind.Esef, "*", TestContext.Current.CancellationToken);
        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheFirstNight_WalksTheIndex_TiesByLei_ReadsOldestFirst_AndStoresVersionsNotes_AndSize()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        var instrument = await SeedAsync(harness);

        await RunAsync(harness);

        await using var read = harness.NewContext();
        var run = await read.MarketRefreshRuns.SingleAsync(r => r.Kind == MarketRunKind.Esef, TestContext.Current.CancellationToken);
        run.Status.ShouldBe(MarketRunStatus.Succeeded, run.ErrorCode);

        var companies = await read.OfficialCompanies.Where(c => c.Source == "esef").ToListAsync(TestContext.Current.CancellationToken);
        companies.Select(c => (c.Identifier, c.Country, c.Region)).Order().ShouldBe([(LeiA, "ES", HomeRegion.Europe), (LeiB, "FR", HomeRegion.Europe)]);
        var a = companies.Single(c => c.Identifier == LeiA);
        var b = companies.Single(c => c.Identifier == LeiB);

        // The stock is tied by its issuer's LEI (whatever its case); the other company stays without an instrument.
        var stock = await read.MarketInstruments.SingleAsync(i => i.Id == instrument, TestContext.Current.CancellationToken);
        (stock.OfficialCompanyId, stock.OfficialLinkOrigin).ShouldBe((a.Id, OfficialLinkOrigin.Lei));

        // Four fiscal years from three reports of two years each; the comparative that repeated a stored value added nothing, and the restated 2024 has both versions.
        var years = await read.FundamentalYears.Where(y => y.CompanyId == a.Id).ToListAsync(TestContext.Current.CancellationToken);
        years.Where(y => y.SupersededAt == null).Select(y => y.FiscalYear).Order().ShouldBe([2022, 2023, 2024, 2025]);
        years.Count(y => y.FiscalYear == 2023).ShouldBe(1);
        var y2024 = years.Where(y => y.FiscalYear == 2024).OrderBy(y => y.FiledOn).ToList();
        y2024.Select(y => y.Revenue).ShouldBe([120m, 118m]);
        y2024.Select(y => y.SupersededAt != null).ShouldBe([true, false]);
        years.ShouldAllBe(y => y.Source == "esef" && y.InstrumentId == null && y.Form == "ESEF" && y.Currency == "EUR");
        // A report the register dates by publication says so; one it only added says so too, a later and so conservative day.
        years.Single(y => y.FiscalYear == 2022).DateBasis.ShouldBe("published");
        (y2024[1].DateBasis, y2024[1].FiledOn, y2024[1].Accession).ShouldBe(("date-added", new DateOnly(2026, 9, 1), "esef:1003"));

        // The notes of the two latest reports of the linked company, as named sections with the application's own labels; the unlinked company has none.
        var filings = await read.OfficialFilings.Where(f => f.CompanyId == a.Id).OrderBy(f => f.FiledOn).ToListAsync(TestContext.Current.CancellationToken);
        filings.Select(f => f.Accession).ShouldBe(["esef:1002", "esef:1003"]);
        var sections = await read.FilingSections.Where(s => filings.Select(f => f.Id).Contains(s.FilingId)).ToListAsync(TestContext.Current.CancellationToken);
        sections.Select(s => s.Key).Distinct().Order().ShouldBe(["activities", "risk-management", "segments"]);
        sections.Single(s => s.Key == "segments").Heading.ShouldBe("Reportable segments");
        sections.ShouldAllBe(s => !s.Text.Contains('<', StringComparison.Ordinal));
        (await read.OfficialFilings.AnyAsync(f => f.CompanyId == b.Id, TestContext.Current.CancellationToken)).ShouldBeFalse();

        // The unlinked company's size is its latest revenue, never called a market cap.
        (b.SizeBasis, b.SizeValue).ShouldBe(("revenue", 300m));
        a.LastAnnualFiledOn.ShouldBe(new DateOnly(2026, 9, 1));
        (await read.OfficialReports.CountAsync(r => r.ReadAt != null, TestContext.Current.CancellationToken)).ShouldBe(4);

        // The index cursor is the newest day added.
        (await read.OfficialSourceStates.SingleAsync(s => s.Source == "esef", TestContext.Current.CancellationToken)).IndexCursorAt.ShouldBe(At(2026, 9, 1));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARepeatedNight_ReadsNothingAgain_AndAddsNothing()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        await SeedAsync(harness);
        await RunAsync(harness);
        await using var before = harness.NewContext();
        var (rows, filings, sections) = (await before.FundamentalYears.CountAsync(TestContext.Current.CancellationToken), await before.OfficialFilings.CountAsync(TestContext.Current.CancellationToken), await before.FilingSections.CountAsync(TestContext.Current.CancellationToken));
        harness.Esef.Calls.Clear();
        harness.Clock.Now = Night.AddDays(1);

        await RunAsync(harness);

        harness.Esef.Calls.ShouldAllBe(c => c == "index"); // the cursor's own report comes back and is recognised; no report is read twice
        await using var after = harness.NewContext();
        (await after.FundamentalYears.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(rows);
        (await after.OfficialFilings.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(filings);
        (await after.FilingSections.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(sections);
        (await after.OfficialReports.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(4);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ANewReportAddedLater_IsPickedUpFromTheCursor_AndOnlyThatOneIsRead()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        await SeedAsync(harness);
        await RunAsync(harness);
        harness.Esef.Index.Add(Entry("1004", LeiA, "Acme Energia SA", "ES", 2026, At(2026, 12, 14), At(2026, 12, 10)));
        harness.Esef.Reports["1004"] = new Spec([new Year(2026, 150m, 15m, 1_300m), new Year(2025, 140m, 14m, 1_200m)]);
        harness.Esef.Calls.Clear();
        harness.Clock.Now = Night.AddDays(1);

        await RunAsync(harness);

        harness.Esef.Calls.Where(c => c.StartsWith("report:", StringComparison.Ordinal)).ShouldBe(["report:1004:notes"]);
        await using var read = harness.NewContext();
        (await read.FundamentalYears.Where(y => y.SupersededAt == null && y.Revenue == 150m).CountAsync(TestContext.Current.CancellationToken)).ShouldBe(1);
        // 2025 stated again with the same values: still one version of it.
        (await read.FundamentalYears.CountAsync(y => y.FiscalYear == 2025 && y.Source == "esef" && y.CompanyId != null && y.Revenue == 140m, TestContext.Current.CancellationToken)).ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheTimeBudget_StopsTheNight_AndTheNextOneContinuesWithoutRepeating()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night, configure: o => o.Esef.RunTimeBudget = TimeSpan.FromMinutes(30));
        await SeedAsync(harness);
        harness.Esef.OnRead = _ => harness.Clock.Now = harness.Clock.Now.AddMinutes(11);

        await RunAsync(harness);

        await using (var db = harness.NewContext())
        {
            var read = await db.OfficialReports.CountAsync(r => r.ReadAt != null, TestContext.Current.CancellationToken);
            read.ShouldBeInRange(1, 3);
        }

        harness.Clock.Now = Night.AddDays(1);
        harness.Esef.Calls.Clear();
        harness.Esef.OnRead = null;
        await RunAsync(harness);

        await using var after = harness.NewContext();
        (await after.OfficialReports.CountAsync(r => r.ReadAt != null, TestContext.Current.CancellationToken)).ShouldBe(4);
        harness.Esef.Calls.Count(c => c.StartsWith("report:", StringComparison.Ordinal)).ShouldBeLessThan(4);
        (await after.FundamentalYears.CountAsync(y => y.CompanyId != null && y.SupersededAt == null && y.Source == "esef", TestContext.Current.CancellationToken)).ShouldBe(4 + 2);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AReportTheRegisterNoLongerHas_IsGivenUpOn_AndTheRestAreStillRead()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        await SeedAsync(harness);
        harness.Esef.Reports.Remove("1001");

        await RunAsync(harness);

        await using var read = harness.NewContext();
        var gone = await read.OfficialReports.SingleAsync(r => r.ReportId == "1001", TestContext.Current.CancellationToken);
        (gone.ReadAt, gone.LastErrorCode).ShouldBe((null, "not-found"));
        (await read.OfficialReports.CountAsync(r => r.ReadAt != null, TestContext.Current.CancellationToken)).ShouldBe(3);
        harness.Esef.Calls.Clear();
        harness.Clock.Now = Night.AddDays(1);
        await RunAsync(harness);
        harness.Esef.Calls.ShouldNotContain(c => c.StartsWith("report:1001", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARegisterThatRefuses_FailsTheRunWithItsCode_WhenNothingGotDone()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        await SeedAsync(harness);
        harness.Esef.FailIndexWith = "rate-limited";

        await RunAsync(harness);

        await using var read = harness.NewContext();
        var run = await read.MarketRefreshRuns.SingleAsync(r => r.Kind == MarketRunKind.Esef, TestContext.Current.CancellationToken);
        (run.Status, run.ErrorCode).ShouldBe((MarketRunStatus.Failed, "rate-limited"));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ALinkSetByAPerson_IsNeverReplaced_AndTheLogsCarryCountsAndCodesOnly()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        var instrument = await SeedAsync(harness);
        Guid other;
        await using (var db = harness.NewContext())
        {
            var company = new OfficialCompany { Source = "esef", Identifier = "CCCCCCCCCCCCCCCCCC03", Name = "Gamma", InUniverse = true };
            db.OfficialCompanies.Add(company);
            (await db.MarketInstruments.SingleAsync(i => i.Id == instrument, TestContext.Current.CancellationToken)).OfficialCompanyId = company.Id;
            (await db.MarketInstruments.SingleAsync(i => i.Id == instrument, TestContext.Current.CancellationToken)).OfficialLinkOrigin = OfficialLinkOrigin.Manual;
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            other = company.Id;
        }

        await RunAsync(harness);

        await using var read = harness.NewContext();
        (await read.MarketInstruments.SingleAsync(i => i.Id == instrument, TestContext.Current.CancellationToken)).OfficialCompanyId.ShouldBe(other);
        harness.Logs.Entries.ShouldNotBeEmpty();
        foreach (var entry in harness.Logs.Entries)
        {
            foreach (var word in new[] { LeiA, LeiB, "Acme", "Beta", "1003", "invented", "140", "1200" })
            {
                entry.ShouldNotContain(word, Case.Insensitive);
            }
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task MoreReportsInOneInstantThanAPageHolds_AreAllIndexed_BeforeTheCursorMovesOn()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night, configure: o => o.Esef.IndexPageSize = 2);
        var crowd = At(2026, 6, 1);
        foreach (var id in new[] { "3001", "3002", "3003", "3004", "3005" })
        {
            harness.Esef.Index.Add(Entry(id, LeiB, "Beta Sarl", "FR", 2025, crowd, null));
        }

        harness.Esef.Index.Add(Entry("3006", LeiB, "Beta Sarl", "FR", 2025, At(2026, 7, 1), null));

        await RunAsync(harness);

        await using var read = harness.NewContext();
        (await read.OfficialReports.Select(r => r.ReportId).OrderBy(r => r).ToListAsync(TestContext.Current.CancellationToken)).ShouldBe(["3001", "3002", "3003", "3004", "3005", "3006"]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AReportThatKeepsResettingTheConnection_CostsItsOwnAttempts_AndDoesNotBlockTheOthers()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        await SeedAsync(harness);
        harness.Esef.FailReports["1002"] = "network";

        await RunAsync(harness);

        await using var read = harness.NewContext();
        var bad = await read.OfficialReports.SingleAsync(r => r.ReportId == "1002", TestContext.Current.CancellationToken);
        (bad.ReadAt, bad.Attempts, bad.LastErrorCode).ShouldBe((null, 1, "network"));
        // The rest were still read (the failing one was first only among its company's, and the other company comes after).
        (await read.OfficialReports.CountAsync(r => r.ReadAt != null, TestContext.Current.CancellationToken)).ShouldBe(3);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AStockTiedAfterItsReportsWereRead_StillGetsTheirNotes()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        var instrument = await SeedAsync(harness);
        await using (var db = harness.NewContext())
        {
            (await db.MarketInstruments.SingleAsync(i => i.Id == instrument, TestContext.Current.CancellationToken)).IssuerLei = null;
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await RunAsync(harness);
        await using (var db = harness.NewContext())
        {
            (await db.OfficialFilings.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(0);
            (await db.MarketInstruments.SingleAsync(i => i.Id == instrument, TestContext.Current.CancellationToken)).IssuerLei = LeiA;
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        harness.Clock.Now = Night.AddDays(1);
        await RunAsync(harness);

        await using var read = harness.NewContext();
        (await read.OfficialFilings.Select(f => f.Accession).OrderBy(a => a).ToListAsync(TestContext.Current.CancellationToken)).ShouldBe(["esef:1002", "esef:1003"]);
        // Reading them again added no version of the figures.
        (await read.FundamentalYears.CountAsync(y => y.Accession != null && y.Accession.StartsWith("esef:100") && y.FiscalYear == 2024, TestContext.Current.CancellationToken)).ShouldBe(2);
    }
}

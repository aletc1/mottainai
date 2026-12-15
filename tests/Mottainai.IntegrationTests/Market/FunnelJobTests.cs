using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market;
using Mottainai.Web.Infrastructure.Market.Refresh;
using static Mottainai.IntegrationTests.Market.FunnelHarness;

namespace Mottainai.IntegrationTests.Market;

public class FunnelJobTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFirstRun_RanksTheStocksOfTheRankedRegionsOnly_AndPublishesTheSnapshot()
    {
        var captured = new Captured();
        await using var harness = await CreateAsync(postgres, captured);
        await SeedAsync(harness, 100, SixRegions);

        var runId = await RunAsync(harness);

        await using var db = harness.NewContext();
        var run = await db.FunnelRuns.SingleAsync(Ct);
        run.Id.ShouldBe(runId);
        run.ParamsVersion.ShouldBe(1);
        run.PreviousRunId.ShouldBeNull();
        run.AsOf.ShouldBe(Monday.AddSeconds(0), TimeSpan.FromMinutes(1)); // the run row's own time (a manual run)
        // Only the ranked regions are read: 34 of the 100 stocks are in the US or Europe, and the rest of the universe is not evaluated at all.
        run.Evaluated.ShouldBe(34);

        var rows = await db.FunnelEvaluations.AsNoTracking().ToListAsync(Ct);
        rows.Count.ShouldBe(34);
        rows.ShouldAllBe(r => r.Region == HomeRegion.US || r.Region == HomeRegion.Europe);
        rows.ShouldAllBe(r => r.Stage == 5 && r.GlobalRank != null);

        // Ranks 1..N with no gap and no repeat, and every scored company has its percentiles and a valuation.
        var ranks = rows.Where(r => r.GlobalRank != null).Select(r => r.GlobalRank!.Value).Order().ToList();
        ranks.ShouldBe(Enumerable.Range(1, ranks.Count));
        rows.Where(r => r.GlobalRank != null).ShouldAllBe(r => r.Score != null && r.QualityPct != null && r.PricePct != null && r.Valuation != null);

        // Metrics only for the ones that got to the filters; counts per stage and region are on the run.
        (await db.FunnelMetrics.CountAsync(Ct)).ShouldBe(ranks.Count);
        var counts = FunnelJson.Read<FunnelCounts>(run.Counts)!;
        counts.Stages["5"].Values.Sum().ShouldBe(ranks.Count);
        counts.Dropped.ShouldBeEmpty();

        // The first run is all entries: the global list and each ranked region's.
        var global = await db.FocusChanges.AsNoTracking().Where(c => c.Scope == "global").ToListAsync(Ct);
        global.Count.ShouldBe(20); // thirty would fit, but the global list takes five companies of a sector at most and there are four sectors
        global.ShouldAllBe(c => c.Change == "Entered" && c.Reason == "Score");
        (await db.FocusChanges.AsNoTracking().Select(c => c.Scope).Distinct().OrderBy(s => s).ToListAsync(Ct)).ShouldBe(["global", "region:Europe", "region:US"]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSameDataTwice_GivesTheSameRanks_AndNoMovements()
    {
        var captured = new Captured();
        await using var harness = await CreateAsync(postgres, captured);
        await SeedAsync(harness, 60, [HomeRegion.US, HomeRegion.Europe]);

        var first = await RunAsync(harness);
        await AdvanceAsync(harness, 7);
        var second = await RunAsync(harness);

        await using var db = harness.NewContext();
        string Fingerprint(IEnumerable<MarketFunnelEvaluation> rows) => string.Join("|", rows.OrderBy(r => r.InstrumentId).Select(r => $"{r.InstrumentId}:{r.Stage}:{r.GlobalRank}:{r.Score}:{r.QualityPct}:{r.PricePct}:{r.Valuation}"));
        var a = await db.FunnelEvaluations.AsNoTracking().Where(r => r.RunId == first).ToListAsync(Ct);
        var b = await db.FunnelEvaluations.AsNoTracking().Where(r => r.RunId == second).ToListAsync(Ct);
        Fingerprint(b).ShouldBe(Fingerprint(a));
        (await db.FocusChanges.CountAsync(c => c.RunId == second, Ct)).ShouldBe(0);
        (await db.FunnelRuns.SingleAsync(r => r.Id == second, Ct)).PreviousRunId.ShouldBe(first);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ASecondRun_HasEntriesExitsAndMovesWithTheirReasons()
    {
        var captured = new Captured();
        await using var harness = await CreateAsync(postgres, captured, o => o.Funnel = new FunnelParameters { FocusSize = 5, MaxPerSectorGlobal = 0 });
        var ids = await SeedAsync(harness, 40, [HomeRegion.US, HomeRegion.Europe]);
        var first = await RunAsync(harness);

        List<Guid> top;
        await using (var db = harness.NewContext())
        {
            top = await db.FunnelEvaluations.Where(e => e.RunId == first && e.GlobalRank <= 5).OrderBy(e => e.GlobalRank).Select(e => e.InstrumentId).ToListAsync(Ct);
        }

        // Next week the number one stops generating cash (a filter), the number three loses its price (data), and a company outside the five gets a much better operating income.
        await AdvanceAsync(harness, 7);
        await using (var db = harness.NewContext())
        {
            foreach (var y in await db.FundamentalYears.Where(y => y.InstrumentId == top[0]).ToListAsync(Ct))
            {
                y.SetFigure(FundamentalFigures.FreeCashFlow, -5m);
            }

            (await db.FundamentalSnapshots.SingleAsync(s => s.InstrumentId == top[2], Ct)).PriceAt = harness.Clock.Now.AddDays(-20);
            var outsider = ids.Except(top).First();
            foreach (var y in await db.FundamentalYears.Where(y => y.InstrumentId == outsider).ToListAsync(Ct))
            {
                y.SetFigure(FundamentalFigures.OperatingIncome, 400m);
            }

            await db.SaveChangesAsync(Ct);
        }

        var second = await RunAsync(harness);

        await using var read = harness.NewContext();
        var changes = await read.FocusChanges.AsNoTracking().Where(c => c.RunId == second && c.Scope == "global").ToListAsync(Ct);
        var exitFilter = changes.Single(c => c.InstrumentId == top[0]);
        (exitFilter.Change, exitFilter.Reason, exitFilter.ReasonDetail, exitFilter.PreviousRank, exitFilter.NewStage).ShouldBe(("Exited", "Filter", "fcf-positive", 1, 2));
        var exitData = changes.Single(c => c.InstrumentId == top[2]);
        (exitData.Change, exitData.Reason, exitData.ReasonDetail).ShouldBe(("Exited", "Data", "stale-price"));
        changes.ShouldContain(c => c.Change == "Entered" && c.NewRank != null);
        changes.Where(c => c.Change == "Moved").ShouldAllBe(c => c.PreviousRank != c.NewRank);
        changes.Select(c => c.Reason).Distinct().ShouldNotContain("Params");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task OfficialAccounts_FillWhatYahooLacks_AndShareClassesOfOneCompanyAreRankedOnce()
    {
        var captured = new Captured();
        await using var harness = await CreateAsync(postgres, captured);
        // co-000 and co-001 are two share classes of one SEC company; co-000 has two Yahoo years only, co-001 none that count, co-002 is a control with no official company.
        var ids = await SeedAsync(harness, 6, [HomeRegion.US], (i, years) =>
        {
            if (i <= 1)
            {
                years.RemoveRange(0, 2);
            }
        });

        await using (var db = harness.NewContext())
        {
            var company = new OfficialCompany { Source = "sec", Identifier = "0001999020", Name = "co-official", InUniverse = true, Tickers = ["COA", "COB"] };
            db.OfficialCompanies.Add(company);
            foreach (var id in ids.Take(2))
            {
                (await db.MarketInstruments.SingleAsync(x => x.Id == id, Ct)).OfficialCompanyId = company.Id;
            }

            var now = harness.Clock.Now;
            for (var fy = 2022; fy <= 2025; fy++)
            {
                var y = new MarketFundamentalYear
                {
                    CompanyId = company.Id, FiscalYear = fy, PeriodEnd = new DateOnly(fy, 12, 31), Currency = "EUR", Source = MarketSources.Sec, FetchedAt = now, LastConfirmedAt = now,
                    FiledOn = new DateOnly(fy + 1, 2, 20), Accession = $"0001999020-{fy - 2000 + 1}-000001", Form = "10-K", DateBasis = "filed",
                };
                y.SetFigure(FundamentalFigures.OperatingIncome, 90m);
                y.SetFigure(FundamentalFigures.TotalAssets, 1000m);
                y.SetFigure(FundamentalFigures.FreeCashFlow, 80m);
                y.SetFigure(FundamentalFigures.Ebitda, 150m);
                y.SetFigure(FundamentalFigures.TotalDebt, 100m);
                y.SetFigure(FundamentalFigures.Cash, 50m);
                y.SetFigure(FundamentalFigures.SharesOutstanding, 100m);
                y.SetFigure(FundamentalFigures.NetIncome, 100m);
                y.SetFigure(FundamentalFigures.EpsDiluted, 1m + (fy - 2022) * 0.1m);
                db.FundamentalYears.Add(y);
            }

            await db.SaveChangesAsync(Ct);
        }

        await RunAsync(harness);

        await using var read = harness.NewContext();
        var rows = await read.FunnelEvaluations.AsNoTracking().ToListAsync(Ct);
        var byKey = (await read.MarketInstruments.AsNoTracking().ToListAsync(Ct)).ToDictionary(i => i.Id, i => i.Key);
        MarketFunnelEvaluation Row(string key) => rows.Single(r => byKey[r.InstrumentId] == key);

        // Without the official accounts both classes would drop for too few years; with them, the bigger class is ranked and the other says it is the same company.
        Row("co-001").Stage.ShouldBe(5);
        (Row("co-000").FailedRule, Row("co-000").FailedValue).ShouldBe(("share-class", "co-001"));
        Row("co-002").Stage.ShouldBe(5);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AChangeOfParameters_IsRecorded_AndEveryMovementItCausesCarriesIt()
    {
        var captured = new Captured();
        await using var harness = await CreateAsync(postgres, captured, o => o.Funnel = new FunnelParameters { FocusSize = 5, MaxPerSectorGlobal = 0 });
        await SeedAsync(harness, 40, [HomeRegion.US, HomeRegion.Europe]);
        await RunAsync(harness);

        captured.Options.Funnel = captured.Options.Funnel with { QualityWeight = 4m }; // the weights change who is on top
        await AdvanceAsync(harness, 7);
        var second = await RunAsync(harness);

        await using var db = harness.NewContext();
        var run = await db.FunnelRuns.SingleAsync(r => r.Id == second, Ct);
        run.ParamsVersion.ShouldBe(2);
        FunnelJson.Read<FunnelParameters>(run.Params)!.QualityWeight.ShouldBe(4m);
        var changes = await db.FocusChanges.AsNoTracking().Where(c => c.RunId == second).ToListAsync(Ct);
        changes.ShouldNotBeEmpty();
        changes.ShouldAllBe(c => c.Reason == "Params");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AWindowIsPlannedOnce_AndARetryAfterThePublicationPublishesNothingTwice()
    {
        var captured = new Captured();
        await using var harness = await CreateAsync(postgres, captured);
        await SeedAsync(harness, 20, [HomeRegion.US]);

        // Monday 06:00 Madrid is 05:00 UTC in December.
        var now = new DateTimeOffset(2026, 12, 14, 5, 10, 0, TimeSpan.Zero);
        await harness.Refresh.PlanAsync(now, Ct);
        await harness.Refresh.PlanAsync(now.AddMinutes(1), Ct);
        await using (var db = harness.NewContext())
        {
            (await db.MarketRefreshRuns.CountAsync(r => r.Kind == MarketRunKind.Funnel, Ct)).ShouldBe(1);
        }

        // The job run twice for the same refresh run (a retry after the commit) writes the snapshot once and reports the same counts.
        var job = harness.Services.GetServices<IMarketRefreshJob>().OfType<FunnelJob>().Single();
        var row = new MarketRefreshRun { Kind = MarketRunKind.Funnel, Scope = "*", WindowAt = now, Trigger = MarketRunTrigger.Scheduled, Status = MarketRunStatus.Running, CreatedAt = now };
        var first = await job.RunAsync(row, Ct);
        var again = await job.RunAsync(row, Ct);

        again.ShouldBe(first);
        await using var read = harness.NewContext();
        (await read.FunnelRuns.CountAsync(r => r.RefreshRunId == row.Id, Ct)).ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task OnlyTheLastRunsKeepTheirMetrics_TheRanksAndMovementsStayForAll()
    {
        var captured = new Captured();
        await using var harness = await CreateAsync(postgres, captured, o => o.Funnel = new FunnelParameters { MetricsRetentionRuns = 2 });
        await SeedAsync(harness, 20, [HomeRegion.US]);
        var runs = new List<Guid>();
        for (var week = 0; week < 3; week++)
        {
            if (week > 0)
            {
                await AdvanceAsync(harness, 7);
            }

            runs.Add(await RunAsync(harness));
        }

        await using var db = harness.NewContext();
        (await db.FunnelMetrics.CountAsync(m => m.RunId == runs[0], Ct)).ShouldBe(0);
        (await db.FunnelMetrics.CountAsync(m => m.RunId == runs[1], Ct)).ShouldBeGreaterThan(0);
        (await db.FunnelMetrics.CountAsync(m => m.RunId == runs[2], Ct)).ShouldBeGreaterThan(0);
        foreach (var run in runs)
        {
            (await db.FunnelEvaluations.CountAsync(e => e.RunId == run, Ct)).ShouldBe(20);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARunWithTheRegionsWidened_RanksThemAll()
    {
        var captured = new Captured();
        await using var harness = await CreateAsync(postgres, captured, o => o.Funnel = new FunnelParameters { Regions = SixRegions });
        await SeedAsync(harness, 60, SixRegions);

        await RunAsync(harness);

        await using var db = harness.NewContext();
        (await db.FunnelEvaluations.CountAsync(e => e.GlobalRank != null, Ct)).ShouldBe(60);
        (await db.FocusChanges.Select(c => c.Scope).Distinct().CountAsync(Ct)).ShouldBe(7); // global and six regions
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheLogsOfARun_CarryCountsOnly()
    {
        var captured = new Captured();
        await using var harness = await CreateAsync(postgres, captured);
        await SeedAsync(harness, 20, [HomeRegion.US]);
        await using (var db = harness.NewContext())
        {
            foreach (var instrument in await db.MarketInstruments.ToListAsync(Ct))
            {
                (instrument.Key, instrument.Name) = ("SENTINEL-" + instrument.Key, "SENTINEL");
            }

            await db.SaveChangesAsync(Ct);
        }

        await RunAsync(harness);

        harness.Logs.Entries.ShouldContain(e => e.Contains("event=7108/FunnelPublished"));
        harness.Logs.Entries.ShouldNotContain(e => e.Contains("SENTINEL"));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARegionTakenOutOfTheRanking_LeavesTheFocusWithTheRegionRule()
    {
        var captured = new Captured();
        await using var harness = await CreateAsync(postgres, captured, o => o.Funnel = new FunnelParameters { FocusSize = 30, MaxPerSectorGlobal = 0 });
        await SeedAsync(harness, 40, [HomeRegion.US, HomeRegion.Europe]);
        await RunAsync(harness);

        captured.Options.Funnel = captured.Options.Funnel with { Regions = [HomeRegion.US] };
        await AdvanceAsync(harness, 7);
        var second = await RunAsync(harness);

        await using var db = harness.NewContext();
        var europeans = await db.FunnelEvaluations.AsNoTracking().Where(e => e.RunId == second && e.Region == HomeRegion.Europe).ToListAsync(Ct);
        europeans.Count.ShouldBe(20); // evaluated again, because the previous run had them
        europeans.ShouldAllBe(e => e.Stage == 0 && e.FailedRule == "region" && e.GlobalRank == null);
        var exits = await db.FocusChanges.AsNoTracking().Where(c => c.RunId == second && c.Scope == "global" && c.Change == "Exited").ToListAsync(Ct);
        exits.ShouldNotBeEmpty();
        exits.ShouldAllBe(c => c.Reason == "Params" && c.ReasonDetail == "filter:region");
    }
}

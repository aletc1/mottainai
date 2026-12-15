using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market;
using Mottainai.Web.Infrastructure.Market.Refresh;
using static Mottainai.IntegrationTests.Market.FunnelHarness;

namespace Mottainai.IntegrationTests.Market;

/// <summary>INV-7 against the real database: the run over a synthetic universe, what follows a funnel run, the history of levels, the parameters' version and the on-demand recompute.</summary>
public class CheckJobTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<MarketCheckRun> RunChecksAsync(MarketHarness harness)
    {
        await harness.Refresh.QueueAsync(MarketRunKind.Checks, "*", Ct);
        await harness.Processor.ProcessDueAsync(Ct);
        await using var db = harness.NewContext();

        return await db.CheckRuns.AsNoTracking().OrderByDescending(r => r.AsOf).ThenByDescending(r => r.Id).FirstAsync(Ct);
    }

    private static async Task<MarketHarness> RankedUniverseAsync(PostgresFixture postgres, Captured captured, int count = 40)
    {
        var harness = await CreateAsync(postgres, captured);
        await SeedAsync(harness, count, [HomeRegion.US, HomeRegion.Europe, HomeRegion.Japan]);
        await RunAsync(harness);

        return harness;
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFunnelRunQueuesTheChecks_AndTheChecksCoverTheUniverseOfEveryRegion()
    {
        await using var harness = await RankedUniverseAsync(postgres, new Captured());
        await using (var db = harness.NewContext())
        {
            (await db.MarketRefreshRuns.AnyAsync(r => r.Kind == MarketRunKind.Checks && r.Trigger == MarketRunTrigger.Scheduled, Ct)).ShouldBeTrue();
        }

        // The harness processed the funnel run; the checks run it queued is processed by the next call.
        await harness.Processor.ProcessDueAsync(Ct);

        await using var after = harness.NewContext();
        var run = await after.CheckRuns.AsNoTracking().SingleAsync(Ct);
        run.Evaluated.ShouldBe(40);
        run.ParamsVersion.ShouldBe(1);
        run.FunnelRunId.ShouldBe((await after.FunnelRuns.SingleAsync(Ct)).Id);
        var rows = await after.InstrumentChecks.AsNoTracking().ToListAsync(Ct);
        rows.Select(r => r.InstrumentId).Distinct().Count().ShouldBe(40);
        rows.ShouldAllBe(r => r.RunId == run.Id);

        // A ranked stock reads the weekly run; a Japanese one (the region is not ranked) says so instead of guessing.
        var ranked = await after.MarketInstruments.AsNoTracking().FirstAsync(i => i.Region == HomeRegion.US, Ct);
        var japan = await after.MarketInstruments.AsNoTracking().FirstAsync(i => i.Region == HomeRegion.Japan, Ct);
        rows.Single(r => r.InstrumentId == ranked.Id && r.CheckKey == CheckKeys.QualityVsSector).Level.ShouldNotBe(nameof(CheckLevel.NoData));
        var jp = rows.Where(r => r.InstrumentId == japan.Id).ToDictionary(r => r.CheckKey);
        jp[CheckKeys.PriceVsRange].Level.ShouldBe(nameof(CheckLevel.NoData));
        jp[CheckKeys.PriceVsRange].Reason.ShouldBe("no-funnel-region");
        rows.ShouldNotContain(r => r.Level == nameof(CheckLevel.Ok) && r.Reason == "no-funnel-region");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ASecondRunOverTheSameData_WritesNothing_AndALevelChangeAppendsOneHistoryRow()
    {
        await using var harness = await RankedUniverseAsync(postgres, new Captured(), 20);
        var first = await RunChecksAsync(harness);
        await using (var db = harness.NewContext())
        {
            (await db.CheckChanges.CountAsync(Ct)).ShouldBe(await db.InstrumentChecks.CountAsync(Ct)); // the first computation: one row each, no previous level
            (await db.CheckChanges.AllAsync(c => c.FromLevel == null, Ct)).ShouldBeTrue();
        }

        var second = await RunChecksAsync(harness);
        second.Id.ShouldNotBe(first.Id);
        second.Changed.ShouldBe(0);
        await using (var db = harness.NewContext())
        {
            (await db.CheckChanges.CountAsync(Ct)).ShouldBe(await db.InstrumentChecks.CountAsync(Ct));
        }

        // Ten days pass with no new price: the price is stale, and only that line (and the ones that read the days) change.
        harness.Clock.Now = harness.Clock.Now.AddDays(10);
        var third = await RunChecksAsync(harness);

        third.Changed.ShouldBeGreaterThan(0);
        await using var after = harness.NewContext();
        var changes = await after.CheckChanges.AsNoTracking().Where(c => c.FromLevel != null).ToListAsync(Ct);
        changes.ShouldNotBeEmpty();
        changes.Select(c => c.CheckKey).Distinct().ShouldContain(CheckKeys.PriceAge);
        changes.Where(c => c.CheckKey == CheckKeys.PriceAge).ShouldAllBe(c => c.FromLevel == nameof(CheckLevel.Ok) && c.ToLevel == nameof(CheckLevel.Alert) && c.RunId == third.Id);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ChangingAThreshold_RaisesTheVersionOfTheParameters_AndTheReferenceIsStoredWithTheRun()
    {
        var captured = new Captured();
        await using var harness = await RankedUniverseAsync(postgres, captured, 12);
        var first = await RunChecksAsync(harness);
        first.ParamsVersion.ShouldBe(1);
        first.ReferenceRate.ShouldBeNull();

        captured.Options.Checks = new CheckParameters { DebtAlert = 4m };
        await using (var db = harness.NewContext())
        {
            db.CheckReferenceRates.Add(new MarketCheckReferenceRate { Rate = 0.025m, Label = "T-bills 12m", AsOf = new DateOnly(2026, 12, 1), SetAt = harness.Clock.Now });
            await db.SaveChangesAsync(Ct);
        }

        var second = await RunChecksAsync(harness);

        second.ParamsVersion.ShouldBe(2);
        second.ParamsHash.ShouldNotBe(first.ParamsHash);
        second.ReferenceRate.ShouldBe(0.025m);
        second.ReferenceLabel.ShouldBe("T-bills 12m");
        System.Text.Json.JsonDocument.Parse(second.Params).RootElement.GetProperty("debtAlert").GetDecimal().ShouldBe(4m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TwoShareClassesOfOneOfficialCompany_BothGetTheirChecks_AndTheRunDoesNotFail()
    {
        var captured = new Captured();
        await using var harness = await CreateAsync(postgres, captured);
        var ids = await SeedAsync(harness, 6, [HomeRegion.US]);
        await using (var db = harness.NewContext())
        {
            var company = new OfficialCompany { Source = "sec", Identifier = "0001999020", Name = "co-official", InUniverse = true, Tickers = ["COA", "COB"] };
            db.OfficialCompanies.Add(company);
            foreach (var id in ids.Take(2))
            {
                (await db.MarketInstruments.SingleAsync(x => x.Id == id, Ct)).OfficialCompanyId = company.Id;
            }

            var now = harness.Clock.Now;
            var y = new MarketFundamentalYear
            {
                CompanyId = company.Id, FiscalYear = 2025, PeriodEnd = new DateOnly(2025, 12, 31), Currency = "EUR", Source = MarketSources.Sec, FetchedAt = now, LastConfirmedAt = now,
                FiledOn = new DateOnly(2026, 2, 20), Accession = "0001999020-26-000001", Form = "10-K", DateBasis = "filed",
                FigureNotes = "{\"ebitda\":{\"concept\":null,\"unit\":null,\"flags\":[\"derived\"]}}",
            };
            y.SetFigure(FundamentalFigures.OperatingIncome, 90m);
            y.SetFigure(FundamentalFigures.Ebitda, 150m);
            y.SetFigure(FundamentalFigures.SharesOutstanding, 100m);
            db.FundamentalYears.Add(y);
            await db.SaveChangesAsync(Ct);
        }

        await RunAsync(harness);
        var run = await RunChecksAsync(harness);

        run.Evaluated.ShouldBeGreaterThanOrEqualTo(6);
        await using var read = harness.NewContext();
        foreach (var id in ids.Take(2))
        {
            // Each class reads the company's flags: the origin line says the EBITDA was derived, for both.
            (await read.InstrumentChecks.AsNoTracking().SingleAsync(c => c.InstrumentId == id && c.CheckKey == CheckKeys.Origin, Ct)).Detail.ShouldContain("figure:ebitda:derived");
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task NewHistory_RecomputesThatStocksChecksAtOnce()
    {
        await using var harness = await RankedUniverseAsync(postgres, new Captured(), 10);
        await RunChecksAsync(harness);
        Guid id;
        await using (var db = harness.NewContext())
        {
            id = (await db.MarketInstruments.AsNoTracking().FirstAsync(i => i.Region == HomeRegion.US, Ct)).Id;
            (await db.InstrumentChecks.AsNoTracking().SingleAsync(c => c.InstrumentId == id && c.CheckKey == CheckKeys.Rise12M, Ct)).Level.ShouldBe(nameof(CheckLevel.NoData));

            // Two years of daily bars, rising 70 % over the last year.
            var last = DateOnly.FromDateTime(harness.Clock.Now.UtcDateTime).AddDays(-1);
            for (var d = 0; d < 800; d++)
            {
                var date = last.AddDays(-d);
                db.MarketDailyBars.Add(new MarketDailyBar { InstrumentId = id, BarDate = date, Close = d <= 365 ? 17m - d * 0.019178m : 10m, AdjClose = 10m, Currency = "EUR", Source = "test", FetchedAt = harness.Clock.Now });
            }

            await db.SaveChangesAsync(Ct);
        }

        await harness.Services.GetRequiredService<ICheckRecomputer>().RecomputeAsync(id, Ct);

        await using var after = harness.NewContext();
        var rise = await after.InstrumentChecks.AsNoTracking().SingleAsync(c => c.InstrumentId == id && c.CheckKey == CheckKeys.Rise12M, Ct);
        rise.Level.ShouldBe(nameof(CheckLevel.Alert));
        rise.RunId.ShouldBeNull();
        (await after.CheckChanges.AsNoTracking().SingleAsync(c => c.InstrumentId == id && c.CheckKey == CheckKeys.Rise12M && c.FromLevel != null, Ct)).ToLevel.ShouldBe(nameof(CheckLevel.Alert));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheLogsOfARun_CarryCountsOnly()
    {
        await using var harness = await CreateAsync(postgres, new Captured());
        await SeedAsync(harness, 12, [HomeRegion.US]);
        await using (var db = harness.NewContext())
        {
            foreach (var instrument in await db.MarketInstruments.ToListAsync(Ct))
            {
                (instrument.Key, instrument.Name) = ("SENTINEL-" + instrument.Key, "SENTINEL");
            }

            await db.SaveChangesAsync(Ct);
        }

        await RunAsync(harness);
        await RunChecksAsync(harness);

        harness.Logs.Entries.ShouldContain(e => e.Contains("event=7119/ChecksPublished"));
        harness.Logs.Entries.ShouldNotContain(e => e.Contains("SENTINEL"));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void TheMovesOfAStock_NeedAYearOfHistory_AndTakeTheCloseOnOrBeforeTheSameDay()
    {
        var series = Enumerable.Range(0, 400).Select(i => (new DateOnly(2025, 11, 1).AddDays(i), 100m + i)).ToList();

        var move = CheckInputs.Move(series)!;

        move.LastDate.ShouldBe(new DateOnly(2025, 11, 1).AddDays(399));
        move.BaseDate.ShouldBe(move.LastDate.AddYears(-1));
        CheckInputs.Move([.. series.Take(300)]).ShouldBeNull();
        CheckInputs.Move([]).ShouldBeNull();
    }
}

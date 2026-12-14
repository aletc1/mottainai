using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market.Catalogue;
using Mottainai.Web.Infrastructure.Market.Refresh;

namespace Mottainai.IntegrationTests.Market;

public class MarketRefreshTests(PostgresFixture postgres)
{
    // Wednesday 2026-01-14, 17:10 UTC: Xetra closed at 16:30 UTC (17:30 Berlin), so its end-of-day window (17:00 UTC) is due.
    private static readonly DateTimeOffset AfterXetraClose = new(2026, 1, 14, 17, 10, 0, TimeSpan.Zero);

    private static QuoteSnapshot Quote(string symbol, decimal price, decimal previousClose) =>
        new(symbol, price, price - previousClose, null, price - 1, price + 1, 50m, 150m, previousClose, 5_000, "Xetra", "EUR", new DateTimeOffset(2026, 1, 14, 16, 30, 0, TimeSpan.Zero));

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TwoReplicasPlanningTheSameWindow_QueueEachRunOnce()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, AfterXetraClose);

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => harness.Refresh.PlanAsync(harness.Clock.Now, TestContext.Current.CancellationToken)));

        await using var db = harness.NewContext();
        var runs = await db.MarketRefreshRuns.ToListAsync(TestContext.Current.CancellationToken);
        runs.GroupBy(r => (r.Kind, r.Scope, r.WindowAt)).ShouldAllBe(g => g.Count() == 1);
        runs.ShouldContain(r => r.Kind == MarketRunKind.EndOfDay && r.Scope == "XETR" && r.WindowAt == new DateTimeOffset(2026, 1, 14, 17, 0, 0, TimeSpan.Zero));
        runs.ShouldAllBe(r => r.Status == MarketRunStatus.Queued && r.Trigger == MarketRunTrigger.Scheduled);

        // A later tick of the same window adds nothing.
        (await harness.Refresh.PlanAsync(harness.Clock.Now.AddMinutes(1), TestContext.Current.CancellationToken)).ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnAdministratorsRefresh_IsRefusedWhileOneIsQueuedOrRunning()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, AfterXetraClose);

        (await harness.Refresh.QueueAsync(MarketRunKind.Catalogue, "*", TestContext.Current.CancellationToken)).ShouldBeTrue();
        (await harness.Refresh.QueueAsync(MarketRunKind.Catalogue, "*", TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EndOfDay_StoresQuotes_AppendsTheBarOnlyWhereThereIsHistory_AndRecomputesRisk()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, AfterXetraClose);
        var withHistory = await harness.AddInstrumentAsync("XX0000000001", "AAA.DE", "XETR");
        var withoutHistory = await harness.AddInstrumentAsync("XX0000000002", "BBB.DE", "XETR");
        await using (var db = harness.NewContext())
        {
            await MarketStore.ApplyHistoryAsync(db, withHistory, new DailyHistory("AAA.DE", "EUR", "Xetra", MarketHarness.Bars(new DateOnly(2026, 1, 2), 12, 100m, 0.95m), []), AfterXetraClose, TestContext.Current.CancellationToken);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // Jan 2..13 is 12 days; the last stored close is 111 (100 + 11), and the source says yesterday's close was 111.
        harness.Data.Quotes["AAA.DE"] = Quote("AAA.DE", 112m, 111m);
        harness.Data.Quotes["BBB.DE"] = Quote("BBB.DE", 20m, 19m);
        await harness.Refresh.QueueAsync(MarketRunKind.EndOfDay, "XETR", TestContext.Current.CancellationToken);

        (await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken)).ShouldBe(1);

        await using var read = harness.NewContext();
        var run = await read.MarketRefreshRuns.SingleAsync(TestContext.Current.CancellationToken);
        (run.Status, run.Total, run.Ok, run.Failed).ShouldBe((MarketRunStatus.Succeeded, 2, 2, 0));
        (await read.MarketQuotes.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(2);
        var bar = await read.MarketDailyBars.SingleAsync(b => b.InstrumentId == withHistory && b.BarDate == new DateOnly(2026, 1, 14), TestContext.Current.CancellationToken);
        bar.Close.ShouldBe(112m);
        bar.AdjClose.ShouldBe(106.4m); // 112 x the last bar's adjustment (0.95)
        (await read.MarketDailyBars.AnyAsync(b => b.InstrumentId == withoutHistory, TestContext.Current.CancellationToken)).ShouldBeFalse();
        (await read.InstrumentRiskMetrics.CountAsync(m => m.InstrumentId == withHistory, TestContext.Current.CancellationToken)).ShouldBe(2); // both bases
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EndOfDay_RunTwiceTheSameDay_AddsNothing()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, AfterXetraClose);
        var id = await harness.AddInstrumentAsync("XX0000000001", "AAA.DE", "XETR");
        await using (var db = harness.NewContext())
        {
            await MarketStore.ApplyHistoryAsync(db, id, new DailyHistory("AAA.DE", "EUR", "Xetra", MarketHarness.Bars(new DateOnly(2026, 1, 2), 12, 100m), []), AfterXetraClose, TestContext.Current.CancellationToken);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        harness.Data.Quotes["AAA.DE"] = Quote("AAA.DE", 112m, 111m);
        for (var i = 0; i < 2; i++)
        {
            await harness.Refresh.QueueAsync(MarketRunKind.EndOfDay, "XETR", TestContext.Current.CancellationToken);
            await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);
        }

        await using var read = harness.NewContext();
        (await read.MarketDailyBars.CountAsync(b => b.InstrumentId == id, TestContext.Current.CancellationToken)).ShouldBe(13);
        (await read.MarketRefreshRuns.CountAsync(r => r.Status == MarketRunStatus.Succeeded, TestContext.Current.CancellationToken)).ShouldBe(2);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EndOfDay_WhenYesterdaysCloseDisagreesWithTheStoredOne_TheHistoryIsDropped_ToBeFetchedAgain()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, AfterXetraClose);
        var id = await harness.AddInstrumentAsync("XX0000000001", "AAA.DE", "XETR");
        await using (var db = harness.NewContext())
        {
            await MarketStore.ApplyHistoryAsync(db, id, new DailyHistory("AAA.DE", "EUR", "Xetra", MarketHarness.Bars(new DateOnly(2026, 1, 2), 12, 100m), []), AfterXetraClose, TestContext.Current.CancellationToken);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // a 2-for-1 split: the source now says yesterday closed at 55.5, the store has 111
        harness.Data.Quotes["AAA.DE"] = Quote("AAA.DE", 56m, 55.5m);
        await harness.Refresh.QueueAsync(MarketRunKind.EndOfDay, "XETR", TestContext.Current.CancellationToken);
        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);

        await using var read = harness.NewContext();
        (await read.MarketDailyBars.AnyAsync(b => b.InstrumentId == id, TestContext.Current.CancellationToken)).ShouldBeFalse();
        (await read.MarketQuotes.SingleAsync(TestContext.Current.CancellationToken)).Price.ShouldBe(56m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ASourceThatFails_EndsTheRunFailedWithItsCode_AndTheLogCarriesNoMarketData()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, AfterXetraClose);
        await harness.AddInstrumentAsync("XX0000000001", "SENTINEL-SYMBOL.DE", "XETR");
        harness.Data.Failure = new MarketSourceException("yahoo", "rate-limited");
        await harness.Refresh.QueueAsync(MarketRunKind.EndOfDay, "XETR", TestContext.Current.CancellationToken);

        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);

        await using var read = harness.NewContext();
        var run = await read.MarketRefreshRuns.SingleAsync(TestContext.Current.CancellationToken);
        (run.Status, run.ErrorCode).ShouldBe((MarketRunStatus.Failed, "rate-limited"));
        harness.Logs.Entries.ShouldContain(e => e.Contains("event=7101/MarketRunFailed", StringComparison.Ordinal));
        harness.Logs.Entries.ShouldNotContain(e => e.Contains("SENTINEL", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AJobThatThrowsSomethingElse_IsRecordedByItsTypeOnly_NeverByItsMessage()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, AfterXetraClose);
        await harness.AddInstrumentAsync("XX0000000001", "AAA.DE", "XETR");
        harness.Data.Crash = new InvalidOperationException("SENTINEL-PRICE 1234.56 for AAA.DE");
        await harness.Refresh.QueueAsync(MarketRunKind.EndOfDay, "XETR", TestContext.Current.CancellationToken);

        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);

        await using var read = harness.NewContext();
        var run = await read.MarketRefreshRuns.SingleAsync(TestContext.Current.CancellationToken);
        (run.Status, run.ErrorCode).ShouldBe((MarketRunStatus.Failed, "unexpected-InvalidOperationException"));
        harness.Logs.Entries.ShouldNotBeEmpty();
        harness.Logs.Entries.ShouldNotContain(e => e.Contains("SENTINEL", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TwoWorkersRacingForOneRun_RunItOnce()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, AfterXetraClose);
        await harness.AddInstrumentAsync("XX0000000001", "AAA.DE", "XETR");
        harness.Data.Quotes["AAA.DE"] = Quote("AAA.DE", 112m, 111m);
        await harness.Refresh.QueueAsync(MarketRunKind.EndOfDay, "XETR", TestContext.Current.CancellationToken);

        await Task.WhenAll(harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken), harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken));

        harness.Data.QuoteCalls.ShouldBe(1);
        await using var read = harness.NewContext();
        (await read.MarketRefreshRuns.SingleAsync(TestContext.Current.CancellationToken)).Attempt.ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARunWhoseLeaseExpired_IsTakenOverByAnotherWorker()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, AfterXetraClose);
        await harness.AddInstrumentAsync("XX0000000001", "AAA.DE", "XETR");
        harness.Data.Quotes["AAA.DE"] = Quote("AAA.DE", 112m, 111m);
        await using (var db = harness.NewContext())
        {
            db.MarketRefreshRuns.Add(new MarketRefreshRun { Kind = MarketRunKind.EndOfDay, Scope = "XETR", Trigger = MarketRunTrigger.Admin, Status = MarketRunStatus.Running, Attempt = 1, CreatedAt = harness.Clock.Now.AddHours(-1), LeaseUntil = harness.Clock.Now.AddMinutes(-1) });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);

        await using var read = harness.NewContext();
        var run = await read.MarketRefreshRuns.SingleAsync(TestContext.Current.CancellationToken);
        (run.Status, run.Attempt).ShouldBe((MarketRunStatus.Succeeded, 2));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARunWithALiveLease_IsLeftAlone()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, AfterXetraClose);
        await using (var db = harness.NewContext())
        {
            db.MarketRefreshRuns.Add(new MarketRefreshRun { Kind = MarketRunKind.EndOfDay, Scope = "XETR", Trigger = MarketRunTrigger.Admin, Status = MarketRunStatus.Running, Attempt = 1, CreatedAt = harness.Clock.Now, LeaseUntil = harness.Clock.Now.AddMinutes(4) });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        (await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken)).ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Fx_LoadsTheHistoryOnce_ThenOnlyTheLatestDay_ForTheConfiguredCurrencies()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, AfterXetraClose, configure: o => o.FxCurrencies = ["USD"]);

        for (var i = 0; i < 2; i++)
        {
            await harness.Refresh.QueueAsync(MarketRunKind.Fx, "ECB", TestContext.Current.CancellationToken);
            await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);
        }

        await using var read = harness.NewContext();
        var rates = await read.FxRates.OrderBy(r => r.RateDate).ToListAsync(TestContext.Current.CancellationToken);
        rates.Select(r => (r.RateDate, r.Currency, r.EurRate)).ShouldBe([(new DateOnly(2026, 1, 13), "USD", 1.19m), (new DateOnly(2026, 1, 14), "USD", 1.2m)]); // ZZZ is not configured
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Fx_BackfillsTheHistory_OfACurrencyAddedToTheListLater()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, AfterXetraClose, configure: o => o.FxCurrencies = ["USD", "ZZZ"]);
        await using (var db = harness.NewContext())
        {
            // The state of an installation that only had USD configured: one day of USD stored, nothing of the newly configured currency.
            db.FxRates.Add(new FxRate { RateDate = new DateOnly(2026, 1, 14), Currency = "USD", EurRate = 1.2m, Source = "ECB" });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await harness.Refresh.QueueAsync(MarketRunKind.Fx, "ECB", TestContext.Current.CancellationToken);
        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);

        await using var read = harness.NewContext();
        var rates = await read.FxRates.OrderBy(r => r.RateDate).ThenBy(r => r.Currency).ToListAsync(TestContext.Current.CancellationToken);
        // The whole history was read again (not only the latest day), so the earlier USD day is there too, and the new currency has its rates.
        rates.Select(r => (r.RateDate, r.Currency)).ShouldBe([(new DateOnly(2026, 1, 13), "USD"), (new DateOnly(2026, 1, 14), "USD"), (new DateOnly(2026, 1, 14), "ZZZ")]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Catalogue_IsIdempotent_DeactivatesWhatVanished_AndKeepsAManualClass()
    {
        var seed = new MarketSeed([new SeedInstrument("oro", "Oro", "Commodity", "GC=F", "Materias primas", null, "USD", null, null, null)], [new SeedOrderItem("oro", null), new SeedOrderItem("XX0000000001", "Acme")]);
        await using var harness = await MarketHarness.CreateAsync(postgres, AfterXetraClose, seed);
        harness.Xetra.Instruments.AddRange([new XetraInstrument("XX0000000001", "ACM", "ACME SA", "EUR", "CS"), new XetraInstrument("XX0000000002", "SWLD", "ISHARES WORLD ETF", "EUR", "ETF")]);

        await harness.Refresh.QueueAsync(MarketRunKind.Catalogue, "*", TestContext.Current.CancellationToken);
        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);

        await using (var read = harness.NewContext())
        {
            var instruments = await read.MarketInstruments.OrderBy(i => i.Key).ToListAsync(TestContext.Current.CancellationToken);
            instruments.Select(i => i.Key).ShouldBe(["oro", "XX0000000001", "XX0000000002"]);
            instruments.Single(i => i.Key == "oro").AssetClass.ShouldBe(AssetClass.Commodity);
            instruments.Single(i => i.Key == "XX0000000001").PopularityRank.ShouldBe(2);
            instruments.Single(i => i.Key == "XX0000000001").Name.ShouldBe("Acme");
            instruments.Single(i => i.Key == "XX0000000002").EtpKind.ShouldBe(EtpKind.Etf);
            (await read.InstrumentSymbols.SingleAsync(TestContext.Current.CancellationToken)).Symbol.ShouldBe("GC=F");
        }

        // Second run, later, with the same catalogue: nothing about the instruments changes (not even their updated instant).
        DateTimeOffset[] before;
        await using (var db = harness.NewContext())
        {
            before = [.. (await db.MarketInstruments.OrderBy(i => i.Key).ToListAsync(TestContext.Current.CancellationToken)).Select(i => i.UpdatedAt)];
        }

        harness.Clock.Now = harness.Clock.Now.AddDays(7);
        await harness.Refresh.QueueAsync(MarketRunKind.Catalogue, "*", TestContext.Current.CancellationToken);
        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);
        await using (var db = harness.NewContext())
        {
            (await db.MarketInstruments.OrderBy(i => i.Key).ToListAsync(TestContext.Current.CancellationToken)).Select(i => i.UpdatedAt).ToArray().ShouldBe(before);
            (await db.MarketInstruments.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(3);
            (await db.BrokerCatalog.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(3);
        }

        // A person sets a class by hand; the instrument then vanishes from the catalogue and the class survives an import.
        await using (var db = harness.NewContext())
        {
            var etf = await db.MarketInstruments.SingleAsync(i => i.Key == "XX0000000002", TestContext.Current.CancellationToken);
            (etf.AssetClass, etf.AssetClassOrigin) = (AssetClass.Index, ClassOrigin.Manual);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        harness.Xetra.Instruments.RemoveAt(1);
        await harness.Refresh.QueueAsync(MarketRunKind.Catalogue, "*", TestContext.Current.CancellationToken);
        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);
        await using (var db = harness.NewContext())
        {
            var etf = await db.MarketInstruments.SingleAsync(i => i.Key == "XX0000000002", TestContext.Current.CancellationToken);
            etf.IsActive.ShouldBeFalse(); // deactivated, never deleted
            etf.AssetClass.ShouldBe(AssetClass.Index);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Warmup_ResolvesSymbolsAndLoadsHistory_ForTheMostPopular()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, AfterXetraClose);
        var id = await harness.AddInstrumentAsync("XX0000000001", symbol: null, venue: null, isin: "XX0000000001");
        await using (var db = harness.NewContext())
        {
            (await db.MarketInstruments.SingleAsync(TestContext.Current.CancellationToken)).PopularityRank = 1;
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        harness.Figi.ByIsin["XX0000000001"] = [new FigiListing("1", null, "AAA", "GY", null, null)];
        harness.Data.Histories["AAA.DE"] = new DailyHistory("AAA.DE", "EUR", "Xetra", MarketHarness.Bars(new DateOnly(2026, 1, 2), 12, 100m), []);
        harness.Data.Quotes["AAA.DE"] = Quote("AAA.DE", 112m, 111m);
        await harness.Refresh.QueueAsync(MarketRunKind.Warmup, "*", TestContext.Current.CancellationToken);

        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);

        await using var read = harness.NewContext();
        (await read.MarketRefreshRuns.SingleAsync(TestContext.Current.CancellationToken)).Ok.ShouldBe(1);
        (await read.InstrumentSymbols.SingleAsync(s => s.InstrumentId == id, TestContext.Current.CancellationToken)).Symbol.ShouldBe("AAA.DE");
        (await read.MarketInstruments.SingleAsync(TestContext.Current.CancellationToken)).Venue.ShouldBe("XETR");
        (await read.MarketQuotes.SingleAsync(TestContext.Current.CancellationToken)).Price.ShouldBe(112m);
        _ = harness.Services.GetRequiredService<MarketSeed>();
    }
}

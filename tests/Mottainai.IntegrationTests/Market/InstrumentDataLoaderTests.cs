using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Market;

namespace Mottainai.IntegrationTests.Market;

[Collection(PostgresCollectionDefinition.Name)]
public class InstrumentDataLoaderTests(PostgresFixture postgres)
{
    // Wednesday 2026-01-14: Xetra is open from 08:00 to 16:30 UTC.
    private static readonly DateTimeOffset XetraOpen = new(2026, 1, 14, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset XetraClosed = new(2026, 1, 14, 18, 0, 0, TimeSpan.Zero);

    private static QuoteSnapshot Quote(string symbol, decimal price) =>
        new(symbol, price, null, null, null, null, null, null, price, null, "Xetra", "EUR", null);

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ConcurrentRequestsForTheSameHistory_ShareOneFetch_AndStoreBarsAndRisk()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, XetraOpen);
        var id = await harness.AddInstrumentAsync("XX0000000001", "AAA.DE", "XETR");
        harness.Data.Histories["AAA.DE"] = new DailyHistory("AAA.DE", "EUR", "Xetra", MarketHarness.Bars(new DateOnly(2025, 1, 2), 300, 100m), []);
        harness.Data.HistoryDelay = TimeSpan.FromMilliseconds(300);

        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => harness.Loader.EnsureHistoryAsync(id, TestContext.Current.CancellationToken)));

        results.ShouldAllBe(r => r == null);
        harness.Data.HistoryCalls.ShouldBe(1);
        await using var db = harness.NewContext();
        (await db.MarketDailyBars.CountAsync(b => b.InstrumentId == id, TestContext.Current.CancellationToken)).ShouldBe(300);
        (await db.InstrumentRiskMetrics.CountAsync(m => m.InstrumentId == id, TestContext.Current.CancellationToken)).ShouldBe(2);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task OnceTheHistoryIsThere_AnotherViewDoesNotAskTheSourceAgain()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, XetraClosed);
        var id = await harness.AddInstrumentAsync("XX0000000001", "AAA.DE", "XETR");
        // Bars up to the last completed session (Wednesday the 14th, after the close).
        harness.Data.Histories["AAA.DE"] = new DailyHistory("AAA.DE", "EUR", "Xetra", MarketHarness.Bars(new DateOnly(2026, 1, 1), 14, 100m), []);

        await harness.Loader.EnsureHistoryAsync(id, TestContext.Current.CancellationToken);
        harness.Clock.Now = harness.Clock.Now.AddMinutes(45);
        await harness.Loader.EnsureHistoryAsync(id, TestContext.Current.CancellationToken);

        harness.Data.HistoryCalls.ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AGap_IsBackfilledWithAWholeHistory()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, XetraClosed);
        var id = await harness.AddInstrumentAsync("XX0000000001", "AAA.DE", "XETR");
        harness.Data.Histories["AAA.DE"] = new DailyHistory("AAA.DE", "EUR", "Xetra", MarketHarness.Bars(new DateOnly(2025, 12, 1), 20, 100m), []); // ends 2025-12-20
        await harness.Loader.EnsureHistoryAsync(id, TestContext.Current.CancellationToken);

        harness.Data.Histories["AAA.DE"] = new DailyHistory("AAA.DE", "EUR", "Xetra", MarketHarness.Bars(new DateOnly(2025, 12, 1), 45, 100m), []); // now ends 2026-01-14
        harness.Clock.Now = harness.Clock.Now.AddHours(1);
        await harness.Loader.EnsureHistoryAsync(id, TestContext.Current.CancellationToken);

        harness.Data.HistoryCalls.ShouldBe(2);
        await using var db = harness.NewContext();
        (await db.MarketDailyBars.CountAsync(b => b.InstrumentId == id, TestContext.Current.CancellationToken)).ShouldBe(45); // the 20 are updated, not duplicated
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnUnknownSymbol_FallsBackToTheNextListing_AndRemembersTheOneThatWorked()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, XetraOpen);
        var id = await harness.AddInstrumentAsync("DE0000000001", symbol: null, venue: null, isin: "DE0000000001");
        harness.Figi.ByIsin["DE0000000001"] = [new FigiListing("1", null, "ACM", "GY", null, null), new FigiListing("2", null, "ACM", "LN", null, null)];
        harness.Data.Histories["ACM.L"] = new DailyHistory("ACM.L", "GBP", "London", MarketHarness.Bars(new DateOnly(2026, 1, 2), 10, 100m), []); // ACM.DE does not exist

        (await harness.Loader.EnsureHistoryAsync(id, TestContext.Current.CancellationToken)).ShouldBeNull();

        harness.Data.HistoryCalls.ShouldBe(2);
        await using var db = harness.NewContext();
        (await db.InstrumentSymbols.SingleAsync(TestContext.Current.CancellationToken)).Symbol.ShouldBe("ACM.L");
        (await db.MarketInstruments.SingleAsync(TestContext.Current.CancellationToken)).Venue.ShouldBe("XLON");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task NoListingThatExists_IsReportedAsSymbolNotFound_NotAnException()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, XetraOpen);
        var id = await harness.AddInstrumentAsync("DE0000000001", symbol: null, venue: null, isin: "DE0000000001");
        harness.Figi.ByIsin["DE0000000001"] = [new FigiListing("1", null, "ACM", "GY", null, null)];

        (await harness.Loader.EnsureHistoryAsync(id, TestContext.Current.CancellationToken)).ShouldBe("symbol-not-found");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ASourceThatIsDown_GivesItsCode_AndLeavesTheStoredDataAlone()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, XetraClosed);
        var id = await harness.AddInstrumentAsync("XX0000000001", "AAA.DE", "XETR");
        harness.Data.Failure = new MarketSourceException("yahoo", "rate-limited");

        (await harness.Loader.EnsureHistoryAsync(id, TestContext.Current.CancellationToken)).ShouldBe("rate-limited");

        await using var db = harness.NewContext();
        (await db.MarketDailyBars.AnyAsync(TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheQuote_IsRefreshedOnlyWhileTheMarketIsOpen_AndStale()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, XetraOpen);
        var id = await harness.AddInstrumentAsync("XX0000000001", "AAA.DE", "XETR");
        harness.Data.Quotes["AAA.DE"] = Quote("AAA.DE", 100m);

        await harness.Loader.EnsureQuoteAsync(id, TestContext.Current.CancellationToken); // none stored: fetched
        await harness.Loader.EnsureQuoteAsync(id, TestContext.Current.CancellationToken); // younger than the TTL: not fetched
        harness.Data.QuoteCalls.ShouldBe(1);

        harness.Clock.Now = XetraOpen.AddSeconds(61);
        harness.Data.Quotes["AAA.DE"] = Quote("AAA.DE", 101m);
        await harness.Loader.EnsureQuoteAsync(id, TestContext.Current.CancellationToken); // open and older than the TTL: fetched
        harness.Data.QuoteCalls.ShouldBe(2);

        harness.Clock.Now = XetraClosed;
        await harness.Loader.EnsureQuoteAsync(id, TestContext.Current.CancellationToken); // closed: the end-of-day quote stands
        harness.Data.QuoteCalls.ShouldBe(2);
        await using var db = harness.NewContext();
        (await db.MarketQuotes.SingleAsync(TestContext.Current.CancellationToken)).Price.ShouldBe(101m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Intraday_IsFetchedWhileOpen_CachedForTheTtl_ServedAfterTheClose_AndNeverPrefetched()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, XetraOpen);
        var id = await harness.AddInstrumentAsync("XX0000000001", "AAA.DE", "XETR");
        var other = await harness.AddInstrumentAsync("XX0000000002", "BBB.DE", "XETR");
        harness.Data.Intraday["AAA.DE"] = new IntradaySeries("AAA.DE", "EUR", [new IntradayBar(XetraOpen.AddMinutes(-5), 100m, 101m, 99m, 100.5m, 10)]);

        var first = await harness.Loader.GetIntradayAsync(id, TestContext.Current.CancellationToken);
        var second = await harness.Loader.GetIntradayAsync(id, TestContext.Current.CancellationToken);
        first!.FromCache.ShouldBeFalse();
        second!.FromCache.ShouldBeTrue();
        second.Bars.ShouldHaveSingleItem().Close.ShouldBe(100.5m);
        harness.Data.IntradayCalls.ShouldBe(1);

        harness.Clock.Now = XetraOpen.AddSeconds(61);
        await harness.Loader.GetIntradayAsync(id, TestContext.Current.CancellationToken);
        harness.Data.IntradayCalls.ShouldBe(2);

        // After the close: the last session's bars, with no call to the source; and an instrument nobody looked at during the session has nothing, and nothing is fetched for it.
        harness.Clock.Now = XetraClosed;
        (await harness.Loader.GetIntradayAsync(id, TestContext.Current.CancellationToken))!.FromCache.ShouldBeTrue();
        (await harness.Loader.GetIntradayAsync(other, TestContext.Current.CancellationToken)).ShouldBeNull();
        harness.Data.IntradayCalls.ShouldBe(2);
    }
}

using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market.Refresh;

namespace Mottainai.IntegrationTests.Market;

public class FundamentalsJobTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Night = new(2026, 12, 14, 0, 45, 0, TimeSpan.Zero);

    private static QuoteSnapshot Quote(string symbol, string currency, decimal? cap) =>
        new(symbol, 10m, 0m, null, 9m, 11m, 5m, 15m, 10m, 1_000, "Test", currency, Night, cap);

    private static FundamentalsData Accounts(string industry = "Specialty Industrial Machinery") => new(
        "yahoo-fundamentals",
        [
            new FundamentalsYear(new DateOnly(2024, 12, 31), "EUR", new Dictionary<string, decimal> { [FundamentalFigures.NetIncome] = 100m }, true),
            new FundamentalsYear(new DateOnly(2025, 12, 31), "EUR", new Dictionary<string, decimal> { [FundamentalFigures.NetIncome] = 120m }, true),
        ],
        new FundamentalsSnapshot(null, null, null, 14m, "EUR", new DateOnly(2025, 12, 31), new DateOnly(2027, 3, 1), "Industrials", industry));

    private static async Task<Guid> AddStockAsync(MarketHarness harness, string isin, string homeMic, HomeRegion region, string? symbol = null, SymbolOrigin origin = SymbolOrigin.Figi)
    {
        await using var db = harness.NewContext();
        var instrument = new MarketInstrument
        {
            Key = isin, Isin = isin, Name = isin, AssetClass = AssetClass.Stock, AssetClassOrigin = ClassOrigin.Rule, SearchText = isin.ToLowerInvariant(), IsActive = true,
            HomeMic = homeMic, HomeMicOrigin = HomeMicOrigin.Frankfurt, Region = region,
        };
        db.MarketInstruments.Add(instrument);
        if (symbol is not null)
        {
            db.InstrumentSymbols.Add(new InstrumentSymbol { InstrumentId = instrument.Id, Provider = "yahoo", Symbol = symbol, Origin = origin });
        }

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return instrument.Id;
    }

    private static async Task AddRateAsync(MarketHarness harness, string currency, decimal perEur)
    {
        await using var db = harness.NewContext();
        db.FxRates.Add(new FxRate { RateDate = new DateOnly(2026, 12, 12), Currency = currency, EurRate = perEur, Source = "ECB" });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task RunAsync(MarketHarness harness, MarketRunKind kind = MarketRunKind.Fundamentals)
    {
        await harness.Refresh.QueueAsync(kind, "*", TestContext.Current.CancellationToken);
        await harness.Processor.ProcessDueAsync(TestContext.Current.CancellationToken);
    }

    private static void Listing(MarketHarness harness, string isin, string ticker, string exchCode) =>
        harness.Figi.ByIsin[isin] = [.. harness.Figi.ByIsin.GetValueOrDefault(isin) ?? [], new FigiListing(Guid.NewGuid().ToString("N")[..12], null, ticker, exchCode, "Common Stock", "Equity")];

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ANight_GivesStocksTheirHomeSymbol_ReadsTheCap_AndFetchesTheAccountsOfTheUniverseOnly()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        await AddRateAsync(harness, "USD", 1.25m);
        var french = await AddStockAsync(harness, "FR0000000001", "XPAR", HomeRegion.Europe);
        var american = await AddStockAsync(harness, "US0000000001", "XNAS", HomeRegion.US);
        var small = await AddStockAsync(harness, "FR0000000002", "XPAR", HomeRegion.Europe);
        Listing(harness, "FR0000000001", "AAA", "GY");
        Listing(harness, "FR0000000001", "AAA", "FP");
        Listing(harness, "US0000000001", "BBB", "UN");
        Listing(harness, "FR0000000002", "CCC", "FP");
        harness.Data.Quotes["AAA.PA"] = Quote("AAA.PA", "EUR", 2_000_000_000m);
        harness.Data.Quotes["BBB"] = Quote("BBB", "USD", 1_250_000_000m);
        harness.Data.Quotes["CCC.PA"] = Quote("CCC.PA", "EUR", 100_000_000m);
        harness.Fundamentals.BySymbol["AAA.PA"] = Accounts();
        harness.Fundamentals.BySymbol["BBB"] = Accounts();
        harness.Fundamentals.BySymbol["CCC.PA"] = Accounts();

        await RunAsync(harness);

        await using var read = harness.NewContext();
        var run = await read.MarketRefreshRuns.SingleAsync(TestContext.Current.CancellationToken);
        (run.Status, run.Total, run.Ok, run.Failed).ShouldBe((MarketRunStatus.Succeeded, 2, 2, 0));
        (await read.InstrumentSymbols.SingleAsync(s => s.InstrumentId == french, TestContext.Current.CancellationToken)).Symbol.ShouldBe("AAA.PA"); // the home line, not the German one
        (await read.InstrumentSymbols.SingleAsync(s => s.InstrumentId == american, TestContext.Current.CancellationToken)).Symbol.ShouldBe("BBB");
        var snapshots = await read.FundamentalSnapshots.ToDictionaryAsync(s => s.InstrumentId, TestContext.Current.CancellationToken);
        snapshots[american].MarketCapEur.ShouldBe(1_000_000_000m); // 1.25 bn USD at 1.25 per euro
        snapshots[small].MarketCapEur.ShouldBe(100_000_000m);
        (await read.FundamentalYears.Where(y => y.InstrumentId == small).AnyAsync(TestContext.Current.CancellationToken)).ShouldBeFalse(); // below the 300 M€ threshold
        (await read.FundamentalYears.CountAsync(y => y.InstrumentId == french && y.SupersededAt == null, TestContext.Current.CancellationToken)).ShouldBe(2);
        (await read.InstrumentClassifications.SingleAsync(c => c.InstrumentId == french, TestContext.Current.CancellationToken)).Origin.ShouldBe(ClassificationOrigin.Yahoo);
        harness.Fundamentals.Asked.ShouldNotContain("CCC.PA");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFreshStock_IsNotFetchedAgain_AStaleOneIs_AndNoYearIsDuplicated()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        var id = await AddStockAsync(harness, "FR0000000001", "XPAR", HomeRegion.Europe, "AAA.PA");
        harness.Data.Quotes["AAA.PA"] = Quote("AAA.PA", "EUR", 2_000_000_000m);
        harness.Fundamentals.BySymbol["AAA.PA"] = Accounts();

        await RunAsync(harness);
        harness.Clock.Now = Night.AddDays(1);
        await RunAsync(harness);
        harness.Fundamentals.Calls.ShouldBe(1);

        harness.Clock.Now = Night.AddDays(8);
        await RunAsync(harness);

        harness.Fundamentals.Calls.ShouldBe(2);
        await using var read = harness.NewContext();
        var years = await read.FundamentalYears.Where(y => y.InstrumentId == id).ToListAsync(TestContext.Current.CancellationToken);
        years.Count.ShouldBe(2);
        years.ShouldAllBe(y => y.SupersededAt == null && y.LastConfirmedAt == Night.AddDays(8));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task WithThePersonalUseSwitchOff_NothingIsAskedOfTheSource()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night, configure: o => o.AllowPersonalUseSources = false);
        await AddStockAsync(harness, "FR0000000001", "XPAR", HomeRegion.Europe, "AAA.PA");
        harness.Data.Quotes["AAA.PA"] = Quote("AAA.PA", "EUR", 2_000_000_000m);
        harness.Fundamentals.BySymbol["AAA.PA"] = Accounts();

        await RunAsync(harness);

        harness.Fundamentals.Calls.ShouldBe(0);
        harness.Data.QuoteCalls.ShouldBe(0);
        await using var read = harness.NewContext();
        (await read.FundamentalYears.AnyAsync(TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AStockPricedOnTheGermanLine_MovesToItsHomeLine_AndItsOldSeriesIsReset_ButAManualSymbolIsNeverTouched()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        var moved = await AddStockAsync(harness, "FR0000000001", "XPAR", HomeRegion.Europe, "AAA.DE");
        var manual = await AddStockAsync(harness, "FR0000000002", "XPAR", HomeRegion.Europe, "CCC.DE", SymbolOrigin.Manual);
        await using (var db = harness.NewContext())
        {
            db.MarketDailyBars.Add(new MarketDailyBar { InstrumentId = moved, BarDate = new DateOnly(2026, 12, 11), Open = 1, High = 1, Low = 1, Close = 1, AdjClose = 1, Volume = 1, FetchedAt = Night, Source = "yahoo" });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        Listing(harness, "FR0000000001", "AAA", "GY");
        Listing(harness, "FR0000000001", "AAA", "FP");
        Listing(harness, "FR0000000002", "CCC", "FP");
        harness.Data.Quotes["AAA.PA"] = Quote("AAA.PA", "EUR", 2_000_000_000m);
        harness.Data.Quotes["CCC.PA"] = Quote("CCC.PA", "EUR", 2_000_000_000m);

        await RunAsync(harness);

        await using var read = harness.NewContext();
        (await read.InstrumentSymbols.SingleAsync(s => s.InstrumentId == moved, TestContext.Current.CancellationToken)).Symbol.ShouldBe("AAA.PA");
        (await read.MarketDailyBars.AnyAsync(b => b.InstrumentId == moved, TestContext.Current.CancellationToken)).ShouldBeFalse();
        (await read.InstrumentSymbols.SingleAsync(s => s.InstrumentId == manual, TestContext.Current.CancellationToken)).Symbol.ShouldBe("CCC.DE");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARateLimitedSource_EndsThePhaseAtTheFirstRefusal_AndOneUnknownStockDoesNotStopTheOthers()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        var good = await AddStockAsync(harness, "FR0000000001", "XPAR", HomeRegion.Europe, "AAA.PA");
        var unknown = await AddStockAsync(harness, "FR0000000002", "XPAR", HomeRegion.Europe, "ZZZ.PA");
        harness.Data.Quotes["AAA.PA"] = Quote("AAA.PA", "EUR", 2_000_000_000m);
        harness.Data.Quotes["ZZZ.PA"] = Quote("ZZZ.PA", "EUR", 1_000_000_000m);
        harness.Fundamentals.BySymbol["AAA.PA"] = Accounts();

        await RunAsync(harness);

        await using (var read = harness.NewContext())
        {
            (await read.FundamentalYears.AnyAsync(y => y.InstrumentId == good, TestContext.Current.CancellationToken)).ShouldBeTrue();
            // The stock Yahoo does not know is recorded with a technical code and left alone for the back-off.
            (await read.FundamentalSnapshots.SingleAsync(s => s.InstrumentId == unknown, TestContext.Current.CancellationToken)).LastErrorCode.ShouldBe("not-found");
        }

        harness.Fundamentals.Failure = new MarketSourceException("yahoo-fundamentals", "rate-limited");
        harness.Clock.Now = Night.AddDays(10);
        var before = harness.Fundamentals.Calls;
        await RunAsync(harness);

        // The first refusal ends the phase: the other stock is not asked, and the run still reports what the earlier phases did.
        (harness.Fundamentals.Calls - before).ShouldBe(1);
        await using var runs = harness.NewContext();
        (await runs.MarketRefreshRuns.OrderByDescending(r => r.CreatedAt).FirstAsync(TestContext.Current.CancellationToken)).Status.ShouldBe(MarketRunStatus.Succeeded);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ASnapshotStoredBeforeThePriceExisted_IsReadAgainOnce_WithoutWaitingForTheCapToAge()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        var id = await AddStockAsync(harness, "FR0000000001", "XPAR", HomeRegion.Europe, "AAA.PA");
        harness.Data.Quotes["AAA.PA"] = Quote("AAA.PA", "EUR", 2_000_000_000m);
        harness.Fundamentals.BySymbol["AAA.PA"] = Accounts();
        await RunAsync(harness);
        await using (var write = harness.NewContext())
        {
            var snapshot = await write.FundamentalSnapshots.SingleAsync(s => s.InstrumentId == id, TestContext.Current.CancellationToken);
            (snapshot.Price, snapshot.PriceAt) = (null, null); // what a snapshot of an earlier release looks like
            await write.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        harness.Clock.Now = Night.AddDays(4); // past FailureBackoff, before MarketCapMaxAge
        await RunAsync(harness);

        await using var read = harness.NewContext();
        var after = await read.FundamentalSnapshots.SingleAsync(s => s.InstrumentId == id, TestContext.Current.CancellationToken);
        after.Price.ShouldBe(10m);
        after.PriceAt.ShouldBe(Night.AddDays(4));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AStockWithNoCapInItsQuote_IsNotAskedAgainTheNextNight_AndItsAccountsAreStillRefreshed()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        var id = await AddStockAsync(harness, "FR0000000001", "XPAR", HomeRegion.Europe, "AAA.PA");
        harness.Data.Quotes["AAA.PA"] = Quote("AAA.PA", "EUR", 2_000_000_000m);
        harness.Fundamentals.BySymbol["AAA.PA"] = Accounts();
        await RunAsync(harness);
        harness.Fundamentals.Calls.ShouldBe(1);

        // Eight days later the quote has no cap any more: the stored cap stands, the miss is remembered, and the stale accounts are fetched.
        harness.Clock.Now = Night.AddDays(8);
        harness.Data.Quotes["AAA.PA"] = Quote("AAA.PA", "EUR", null);
        var before = harness.Data.QuoteCalls;
        await RunAsync(harness);
        harness.Fundamentals.Calls.ShouldBe(2);
        harness.Data.QuoteCalls.ShouldBeGreaterThan(before);

        // The next night does not ask for the cap again.
        harness.Clock.Now = Night.AddDays(9);
        before = harness.Data.QuoteCalls;
        await RunAsync(harness);
        harness.Data.QuoteCalls.ShouldBe(before);
        await using var read = harness.NewContext();
        var snapshot = await read.FundamentalSnapshots.SingleAsync(s => s.InstrumentId == id, TestContext.Current.CancellationToken);
        snapshot.LastErrorCode.ShouldBeNull();
        snapshot.MarketCapEur.ShouldBe(2_000_000_000m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnOpenFigiFailureOnTheFirstBatch_DoesNotStopTheStocksThatAlreadyHaveASymbol()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        await AddStockAsync(harness, "FR0000000001", "XPAR", HomeRegion.Europe); // needs a symbol: OpenFIGI will fail for it
        var ready = await AddStockAsync(harness, "FR0000000002", "XPAR", HomeRegion.Europe, "BBB.PA");
        harness.Figi.Failure = new MarketSourceException("openfigi", "timeout");
        harness.Data.Quotes["BBB.PA"] = Quote("BBB.PA", "EUR", 2_000_000_000m);
        harness.Fundamentals.BySymbol["BBB.PA"] = Accounts();

        await RunAsync(harness);

        await using var read = harness.NewContext();
        (await read.MarketRefreshRuns.SingleAsync(TestContext.Current.CancellationToken)).Status.ShouldBe(MarketRunStatus.Succeeded);
        (await read.FundamentalYears.AnyAsync(y => y.InstrumentId == ready, TestContext.Current.CancellationToken)).ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ASymbolThatWasMissingEarlier_NoLongerBlocksTheFirstFetchOfTheAccounts()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        var id = await AddStockAsync(harness, "FR0000000001", "XPAR", HomeRegion.Europe);
        await using (var db = harness.NewContext())
        {
            await FundamentalsStore.RecordFailureAsync(db, id, "yahoo-fundamentals", "symbol-not-found", Night.AddHours(-20), TestContext.Current.CancellationToken);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        Listing(harness, "FR0000000001", "AAA", "FP");
        harness.Data.Quotes["AAA.PA"] = Quote("AAA.PA", "EUR", 2_000_000_000m);
        harness.Fundamentals.BySymbol["AAA.PA"] = Accounts();
        harness.Clock.Now = Night.AddDays(4); // past the back-off of the symbol search

        await RunAsync(harness);

        await using var read = harness.NewContext();
        (await read.FundamentalYears.CountAsync(y => y.InstrumentId == id, TestContext.Current.CancellationToken)).ShouldBe(2);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheLogsOfTheRun_CarryCountsOnly()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        await AddStockAsync(harness, "FR0000000001", "XPAR", HomeRegion.Europe, "SENTINELSYM.PA");
        harness.Data.Quotes["SENTINELSYM.PA"] = Quote("SENTINELSYM.PA", "EUR", 2_000_000_000m);
        harness.Fundamentals.BySymbol["SENTINELSYM.PA"] = Accounts();

        await RunAsync(harness);

        harness.Logs.Entries.ShouldNotBeEmpty();
        harness.Logs.Entries.ShouldAllBe(e => !e.Contains("SENTINELSYM", StringComparison.Ordinal) && !e.Contains("2000000000", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheGleifRun_SetsTheIssuerLei_ButNeverReplacesOneAPersonSet()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Night);
        var plain = await AddStockAsync(harness, "FR0000000001", "XPAR", HomeRegion.Europe);
        var manual = await AddStockAsync(harness, "FR0000000002", "XPAR", HomeRegion.Europe);
        await using (var db = harness.NewContext())
        {
            var row = await db.MarketInstruments.SingleAsync(i => i.Id == manual, TestContext.Current.CancellationToken);
            (row.IssuerLei, row.IssuerOrigin) = ("MANUAL0000000000LEI1", IssuerOrigin.Manual);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        harness.Leis.ByIsin["FR0000000001"] = "AAAAAAAAAAAAAAAAAA01";
        harness.Leis.ByIsin["FR0000000002"] = "BBBBBBBBBBBBBBBBBB02";

        await RunAsync(harness, MarketRunKind.Gleif);

        await using var read = harness.NewContext();
        var rows = await read.MarketInstruments.ToDictionaryAsync(i => i.Id, TestContext.Current.CancellationToken);
        (rows[plain].IssuerLei, rows[plain].IssuerOrigin).ShouldBe(("AAAAAAAAAAAAAAAAAA01", IssuerOrigin.Gleif));
        (rows[manual].IssuerLei, rows[manual].IssuerOrigin).ShouldBe(("MANUAL0000000000LEI1", IssuerOrigin.Manual));
    }
}

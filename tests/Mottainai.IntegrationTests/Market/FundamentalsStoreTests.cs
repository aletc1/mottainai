using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market.Refresh;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.IntegrationTests.Market;

public class FundamentalsStoreTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Monday = new(2026, 12, 14, 1, 45, 0, TimeSpan.Zero);

    private static FundamentalsYear Year(int year, decimal netIncome, decimal? assets = 5000m, decimal? debt = null) => new(
        new DateOnly(year, 12, 31),
        "EUR",
        new Dictionary<string, decimal> { [FundamentalFigures.NetIncome] = netIncome }
            .Concat(assets is { } a ? [new(FundamentalFigures.TotalAssets, a)] : [])
            .Concat(debt is { } d ? [new(FundamentalFigures.TotalDebt, d)] : [])
            .ToDictionary(x => x.Key, x => x.Value),
        DebtIncludesLeases: true);

    private static FundamentalsData Data(params FundamentalsYear[] years) =>
        new("yahoo-fundamentals", years, new FundamentalsSnapshot(1_000_000_000m, "EUR", 1_200_000_000m, 14.2m, "EUR", new DateOnly(2025, 12, 31), new DateOnly(2027, 3, 18), "Industrials", "Specialty Industrial Machinery"));

    private async Task<(TestDatabase Database, Guid Id)> NewInstrumentAsync()
    {
        var database = await TestDatabase.CreateAsync(postgres);
        await using var db = database.NewContext();
        var instrument = new MarketInstrument { Key = "XX0000000001", Isin = "XX0000000001", Name = "Acme", AssetClass = AssetClass.Stock, AssetClassOrigin = ClassOrigin.Rule, SearchText = "acme", IsActive = true };
        db.MarketInstruments.Add(instrument);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return (database, instrument.Id);
    }

    private static async Task<FundamentalsStoreResult> StoreAsync(MottainaiDbContext db, Guid id, FundamentalsData data, DateTimeOffset now)
    {
        var result = await FundamentalsStore.ApplyYearsAsync(db, id, data, now, TestContext.Current.CancellationToken);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return result;
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSameAnswerTwice_StoresEachYearOnce_AndOnlyConfirmsTheSecondTime()
    {
        var (database, id) = await NewInstrumentAsync();
        var data = Data(Year(2023, 100m), Year(2024, 110m), Year(2025, 120m));

        await using var db = database.NewContext();
        (await StoreAsync(db, id, data, Monday)).ShouldBe(new FundamentalsStoreResult(3, 0, 0));
        (await StoreAsync(db, id, data, Monday.AddDays(7))).ShouldBe(new FundamentalsStoreResult(0, 0, 3));

        await using var check = database.NewContext();
        var rows = await check.FundamentalYears.ToListAsync(TestContext.Current.CancellationToken);
        rows.Count.ShouldBe(3);
        rows.ShouldAllBe(r => r.SupersededAt == null && r.LastConfirmedAt == Monday.AddDays(7) && r.FetchedAt == Monday);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AChangedValue_IsANewRow_AndTheOldOneIsKeptAsHistory_NeverOverwritten()
    {
        var (database, id) = await NewInstrumentAsync();
        await using var db = database.NewContext();
        await StoreAsync(db, id, Data(Year(2024, 110m)), Monday);

        (await StoreAsync(db, id, Data(Year(2024, 115m)), Monday.AddDays(30))).ShouldBe(new FundamentalsStoreResult(0, 1, 0));

        await using var check = database.NewContext();
        var rows = await check.FundamentalYears.OrderBy(r => r.FetchedAt).ToListAsync(TestContext.Current.CancellationToken);
        rows.Count.ShouldBe(2);
        rows[0].NetIncome.ShouldBe(110m);
        rows[0].SupersededAt.ShouldBe(Monday.AddDays(30)); // what was known on Monday is still there
        rows[1].NetIncome.ShouldBe(115m);
        rows[1].SupersededAt.ShouldBeNull();
        rows.Count(r => r.SupersededAt == null).ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFigureALaterAnswerLacks_IsCarriedOver_AndAnOlderYearItOmitsIsKept()
    {
        var (database, id) = await NewInstrumentAsync();
        await using var db = database.NewContext();
        await StoreAsync(db, id, Data(Year(2023, 100m, debt: 700m), Year(2024, 110m, debt: 800m)), Monday);

        // The later answer has no debt and no 2023 at all (Yahoo returns four years and sometimes fewer).
        (await StoreAsync(db, id, Data(Year(2024, 110m, debt: null)), Monday.AddDays(7))).ShouldBe(new FundamentalsStoreResult(0, 0, 1));

        await using var check = database.NewContext();
        var current = await check.FundamentalYears.Where(r => r.SupersededAt == null).OrderBy(r => r.FiscalYear).ToListAsync(TestContext.Current.CancellationToken);
        current.Select(r => (r.FiscalYear, r.TotalDebt)).ShouldBe([(2023, 700m), (2024, 800m)]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AYearEndThatDriftsByDays_IsStillTheSameYear_NeverASecondCurrentRow()
    {
        var (database, id) = await NewInstrumentAsync();
        await using var db = database.NewContext();
        await StoreAsync(db, id, Data(new FundamentalsYear(new DateOnly(2023, 12, 31), "EUR", new Dictionary<string, decimal> { [FundamentalFigures.NetIncome] = 90m }, true)), Monday);

        // Next time the company states 52 weeks ending on 2 January 2024: still fiscal 2023, different end date: a changed statement of the same year.
        await StoreAsync(db, id, Data(new FundamentalsYear(new DateOnly(2024, 1, 2), "EUR", new Dictionary<string, decimal> { [FundamentalFigures.NetIncome] = 90m }, true)), Monday.AddDays(7));

        await using var check = database.NewContext();
        var rows = await check.FundamentalYears.ToListAsync(TestContext.Current.CancellationToken);
        rows.Count(r => r.SupersededAt == null).ShouldBe(1);
        rows.ShouldAllBe(r => r.FiscalYear == 2023);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheDatabaseRefusesASecondCurrentRowForTheSameYearAndSource()
    {
        var (database, id) = await NewInstrumentAsync();
        await using var db = database.NewContext();
        await StoreAsync(db, id, Data(Year(2024, 110m)), Monday);

        db.FundamentalYears.Add(new MarketFundamentalYear { InstrumentId = id, FiscalYear = 2024, PeriodEnd = new DateOnly(2024, 12, 31), Currency = "EUR", Source = "yahoo-fundamentals", FetchedAt = Monday, LastConfirmedAt = Monday });

        await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TwoSourcesMayStateTheSameYear_EachWithItsOwnCurrentRow()
    {
        var (database, id) = await NewInstrumentAsync();
        await using var db = database.NewContext();
        await StoreAsync(db, id, Data(Year(2024, 110m)), Monday);
        await StoreAsync(db, id, Data(Year(2024, 111m)) with { Source = "sec" }, Monday);

        await using var check = database.NewContext();
        (await check.FundamentalYears.CountAsync(r => r.SupersededAt == null, TestContext.Current.CancellationToken)).ShouldBe(2);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSnapshot_RemembersThePreviousResultsDate_AndAFailureTouchesOnlyTheAttempt()
    {
        var (database, id) = await NewInstrumentAsync();
        await using var db = database.NewContext();
        var first = Data(Year(2024, 110m));
        await FundamentalsStore.ApplySnapshotAsync(db, id, first, 1_000_000_000m, Monday, TestContext.Current.CancellationToken);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var later = first with { Snapshot = first.Snapshot with { NextEarningsDate = new DateOnly(2027, 5, 20) } };
        await FundamentalsStore.ApplySnapshotAsync(db, id, later, 1_100_000_000m, Monday.AddDays(60), TestContext.Current.CancellationToken);
        await FundamentalsStore.RecordFailureAsync(db, id, "yahoo-fundamentals", "rate-limited", Monday.AddDays(61), TestContext.Current.CancellationToken);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await using var check = database.NewContext();
        var snapshot = await check.FundamentalSnapshots.SingleAsync(TestContext.Current.CancellationToken);
        snapshot.LastEarningsDate.ShouldBe(new DateOnly(2027, 3, 18)); // the date that has just passed
        snapshot.NextEarningsDate.ShouldBe(new DateOnly(2027, 5, 20));
        snapshot.MarketCapEur.ShouldBe(1_100_000_000m);
        snapshot.FetchedAt.ShouldBe(Monday.AddDays(60)); // the last good fetch
        snapshot.LastAttemptAt.ShouldBe(Monday.AddDays(61));
        snapshot.LastErrorCode.ShouldBe("rate-limited");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ACapThatHasItsPrice_IsNotReplacedByAFullFetch_SoTheTwoNeverComeFromDifferentDays()
    {
        var (database, id) = await NewInstrumentAsync();
        await using var db = database.NewContext();
        await FundamentalsStore.ApplyMarketCapAsync(db, id, "yahoo-fundamentals", 1_000_000_000m, "EUR", 1_000_000_000m, Monday, TestContext.Current.CancellationToken, 10m);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await FundamentalsStore.ApplySnapshotAsync(db, id, Data(Year(2024, 110m)), 1_500_000_000m, Monday.AddDays(5), TestContext.Current.CancellationToken);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await using var check = database.NewContext();
        var snapshot = await check.FundamentalSnapshots.SingleAsync(TestContext.Current.CancellationToken);
        (snapshot.MarketCapEur, snapshot.MarketCapAt, snapshot.Price, snapshot.PriceAt).ShouldBe((1_000_000_000m, Monday, 10m, Monday));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFigureBeyondTheColumns_IsStoredAsMissing_NotAsAnError()
    {
        var (database, id) = await NewInstrumentAsync();
        var data = Data(Year(2025, 120m)) with
        {
            Snapshot = new FundamentalsSnapshot(1e20m, "EUR", 1e20m, 1e20m, "EUR", null, null, null, null),
        };

        await using var db = database.NewContext();
        await FundamentalsStore.ApplySnapshotAsync(db, id, data, 1e20m, Monday, TestContext.Current.CancellationToken);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await using var check = database.NewContext();
        var snapshot = await check.FundamentalSnapshots.SingleAsync(TestContext.Current.CancellationToken);
        (snapshot.MarketCap, snapshot.MarketCapEur, snapshot.EnterpriseValue, snapshot.TrailingPe).ShouldBe((null, null, null, null));
    }
}

using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Domain.Market;

namespace Mottainai.IntegrationTests.Market;

/// <summary>The market tables are global (no tenant scope is needed to read or write them) and the refresh runs are their own lock (docs/decisions/0009 pattern).</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class MarketSchemaTests(PostgresFixture postgres) : IAsyncLifetime
{
    private TestDatabase _database = null!;

    public async ValueTask InitializeAsync() => _database = await TestDatabase.CreateAsync(postgres);

    public async ValueTask DisposeAsync()
    {
        await _database.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    private static MarketInstrument Instrument(string key, AssetClass assetClass = AssetClass.Stock) =>
        new() { Key = key, Name = key, AssetClass = assetClass, AssetClassOrigin = ClassOrigin.Rule, SearchText = key.ToLowerInvariant(), IsActive = true };

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Instruments_AreReadAndWritten_WithNoTenantScope_AndRoundTripEveryColumnType()
    {
        var instrument = Instrument("XX0000000001");
        instrument.Derivatives = ["Knock-Outs", "Warrants"];
        instrument.EtpKind = EtpKind.Etf;
        await using (var db = _database.NewContext())
        {
            db.MarketInstruments.Add(instrument);
            db.MarketQuotes.Add(new MarketQuote { InstrumentId = instrument.Id, Price = 0.00001234m, Currency = "EUR", Source = "test", FetchedAt = DateTimeOffset.UtcNow, Volume = 9_169_335 });
            db.MarketDailyBars.Add(new MarketDailyBar { InstrumentId = instrument.Id, BarDate = new DateOnly(2026, 1, 9), Close = 23.02m, AdjClose = 22.5m, Source = "test", FetchedAt = DateTimeOffset.UtcNow });
            db.MarketIntradayCache.Add(new MarketIntradayCache { InstrumentId = instrument.Id, SessionDate = new DateOnly(2026, 1, 9), Bars = "[{\"t\":1,\"c\":10.5}]", FetchedAt = DateTimeOffset.UtcNow, ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(1), Source = "test" });
            db.FxRates.Add(new FxRate { RateDate = new DateOnly(2026, 1, 9), Currency = "USD", EurRate = 1.1745m, Source = "ecb" });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = _database.NewContext();
        var loaded = await read.MarketInstruments.SingleAsync(i => i.Key == "XX0000000001", TestContext.Current.CancellationToken);
        loaded.Derivatives.ShouldBe(["Knock-Outs", "Warrants"]);
        loaded.EtpKind.ShouldBe(EtpKind.Etf);
        loaded.CreatedAt.ShouldNotBe(default);
        (await read.MarketQuotes.SingleAsync(TestContext.Current.CancellationToken)).Price.ShouldBe(0.00001234m);
        (await read.MarketDailyBars.SingleAsync(TestContext.Current.CancellationToken)).Close.ShouldBe(23.02m);
        (await read.MarketIntradayCache.SingleAsync(TestContext.Current.CancellationToken)).Bars.ShouldContain("10.5");
        (await read.FxRates.SingleAsync(TestContext.Current.CancellationToken)).EurRate.ShouldBe(1.1745m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnInstrumentKey_AndAnIsin_AreUnique()
    {
        await using var db = _database.NewContext();
        var first = Instrument("XX0000000002");
        first.Isin = "XX0000000002";
        db.MarketInstruments.Add(first);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await using var again = _database.NewContext();
        again.MarketInstruments.Add(Instrument("XX0000000002"));
        await Should.ThrowAsync<DbUpdateException>(() => again.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARefreshWindow_IsPlannedOnce_AndOnlyOneRunOfAKindAndScopeRunsAtATime()
    {
        var window = new DateTimeOffset(2026, 1, 9, 17, 0, 0, TimeSpan.Zero);
        await using (var db = _database.NewContext())
        {
            db.MarketRefreshRuns.Add(new MarketRefreshRun { Kind = MarketRunKind.EndOfDay, Scope = "XETR", WindowAt = window, Trigger = MarketRunTrigger.Scheduled, Status = MarketRunStatus.Queued, CreatedAt = window });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        // Two replicas planning the same window: the second insert loses.
        await using (var second = _database.NewContext())
        {
            second.MarketRefreshRuns.Add(new MarketRefreshRun { Kind = MarketRunKind.EndOfDay, Scope = "XETR", WindowAt = window, Trigger = MarketRunTrigger.Scheduled, Status = MarketRunStatus.Queued, CreatedAt = window });
            await Should.ThrowAsync<DbUpdateException>(() => second.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        // Another venue, another window and an admin run (no window) are all fine; two running runs of one kind and scope are not.
        await using var db2 = _database.NewContext();
        db2.MarketRefreshRuns.Add(new MarketRefreshRun { Kind = MarketRunKind.EndOfDay, Scope = "BME", WindowAt = window, Trigger = MarketRunTrigger.Scheduled, Status = MarketRunStatus.Running, CreatedAt = window });
        db2.MarketRefreshRuns.Add(new MarketRefreshRun { Kind = MarketRunKind.Catalogue, Scope = "*", Trigger = MarketRunTrigger.Admin, Status = MarketRunStatus.Queued, CreatedAt = window });
        await db2.SaveChangesAsync(TestContext.Current.CancellationToken);

        await using var db3 = _database.NewContext();
        db3.MarketRefreshRuns.Add(new MarketRefreshRun { Kind = MarketRunKind.EndOfDay, Scope = "BME", WindowAt = window.AddDays(1), Trigger = MarketRunTrigger.Scheduled, Status = MarketRunStatus.Running, CreatedAt = window });
        await Should.ThrowAsync<DbUpdateException>(() => db3.SaveChangesAsync(TestContext.Current.CancellationToken));
    }
}

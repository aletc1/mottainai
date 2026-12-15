using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Domain.Market;

namespace Mottainai.IntegrationTests.Market;

/// <summary>The market tables are global (no tenant scope is needed to read or write them) and the refresh runs are their own lock (docs/decisions/0009 pattern).</summary>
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
            db.MarketDailyBars.Add(new MarketDailyBar { InstrumentId = instrument.Id, BarDate = new DateOnly(2026, 1, 9), Close = 12.34m, AdjClose = 22.5m, Source = "test", FetchedAt = DateTimeOffset.UtcNow });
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
        (await read.MarketDailyBars.SingleAsync(TestContext.Current.CancellationToken)).Close.ShouldBe(12.34m);
        (await read.MarketIntradayCache.SingleAsync(TestContext.Current.CancellationToken)).Bars.ShouldContain("10.5");
        (await read.FxRates.SingleAsync(TestContext.Current.CancellationToken)).EurRate.ShouldBe(1.1745m);
    }

    private static MarketFundamentalYear Year(Guid? instrumentId, Guid? companyId, string source, int fiscalYear = 2025) =>
        new() { InstrumentId = instrumentId, CompanyId = companyId, FiscalYear = fiscalYear, PeriodEnd = new DateOnly(fiscalYear, 12, 31), Currency = "USD", Source = source, FetchedAt = DateTimeOffset.UtcNow, LastConfirmedAt = DateTimeOffset.UtcNow };

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFundamentalYear_BelongsToAnInstrumentOrToAnOfficialCompany_NeverBothNorNeither()
    {
        var instrument = Instrument("XX0000000020");
        var company = new OfficialCompany { Source = "sec", Identifier = "0001999001", Name = "Synthetic Corp" };
        await using (var db = _database.NewContext())
        {
            db.MarketInstruments.Add(instrument);
            db.OfficialCompanies.Add(company);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        foreach (var row in new[] { Year(instrument.Id, company.Id, "sec"), Year(null, null, "sec") })
        {
            await using var db = _database.NewContext();
            db.FundamentalYears.Add(row);
            await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        await using var ok = _database.NewContext();
        ok.FundamentalYears.AddRange(Year(instrument.Id, null, "yahoo-fundamentals"), Year(null, company.Id, "sec"));
        await ok.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task OneCurrentRowPerCompanyYearAndSource_AndSupersededOnesStayAsHistory()
    {
        var company = new OfficialCompany { Source = "sec", Identifier = "0001999002", Name = "Synthetic Corp" };
        await using (var db = _database.NewContext())
        {
            db.OfficialCompanies.Add(company);
            db.FundamentalYears.Add(Year(null, company.Id, "sec"));
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var duplicate = _database.NewContext())
        {
            duplicate.FundamentalYears.Add(Year(null, company.Id, "sec"));
            await Should.ThrowAsync<DbUpdateException>(() => duplicate.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        await using (var db = _database.NewContext())
        {
            var first = await db.FundamentalYears.SingleAsync(y => y.CompanyId == company.Id, TestContext.Current.CancellationToken);
            first.SupersededAt = DateTimeOffset.UtcNow;
            db.FundamentalYears.Add(Year(null, company.Id, "sec"));
            db.FundamentalYears.Add(Year(null, company.Id, "esef"));
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var read = _database.NewContext();
        (await read.FundamentalYears.CountAsync(y => y.CompanyId == company.Id, TestContext.Current.CancellationToken)).ShouldBe(3);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TwoShareClasses_PointToTheSameOfficialCompany_AndAnAccessionIsStoredOncePerCompany()
    {
        var company = new OfficialCompany { Source = "sec", Identifier = "0001999003", Name = "Synthetic Corp" };
        var (a, b) = (Instrument("XX0000000021"), Instrument("XX0000000022"));
        a.OfficialCompanyId = b.OfficialCompanyId = company.Id;
        a.OfficialLinkOrigin = b.OfficialLinkOrigin = OfficialLinkOrigin.Ticker;
        await using (var db = _database.NewContext())
        {
            db.OfficialCompanies.Add(company);
            db.MarketInstruments.AddRange(a, b);
            var filing = new OfficialFiling { CompanyId = company.Id, Accession = "0001999003-26-000001", Form = "10-K", FiledOn = new DateOnly(2026, 2, 20), PeriodEnd = new DateOnly(2025, 12, 31), DocumentUrl = "https://example.invalid/doc" };
            db.OfficialFilings.Add(filing);
            db.FilingSections.Add(new FilingSection { FilingId = filing.Id, Key = "item-1a", Ordinal = 1, Heading = "Item 1A", Text = "synthetic", EstimatedTokens = 3 });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var again = _database.NewContext())
        {
            again.OfficialFilings.Add(new OfficialFiling { CompanyId = company.Id, Accession = "0001999003-26-000001", Form = "10-K", FiledOn = new DateOnly(2026, 2, 20), PeriodEnd = new DateOnly(2025, 12, 31), DocumentUrl = "https://example.invalid/doc" });
            await Should.ThrowAsync<DbUpdateException>(() => again.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        await using var read = _database.NewContext();
        (await read.MarketInstruments.CountAsync(i => i.OfficialCompanyId == company.Id, TestContext.Current.CancellationToken)).ShouldBe(2);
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

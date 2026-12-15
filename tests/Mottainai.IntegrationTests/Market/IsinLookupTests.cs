using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Market;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;

namespace Mottainai.IntegrationTests.Market;

public class IsinLookupTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Now = new(2026, 1, 14, 18, 0, 0, TimeSpan.Zero);
    private const string JapanTobacco = "JP3726800000";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static LookupInstrumentHandler Lookup(MarketHarness harness, int perDay = 20) =>
        new(harness.NewContext(), harness.Figi, new Settings(perDay), harness.Clock);

    private sealed class Settings(int perDay) : IMarketSettings
    {
        public bool AllowPersonalUseSources => true;

        public int IsinLookupsPerDay => perDay;

        public decimal FundamentalsMinMarketCapEur => 300_000_000m;

        public IReadOnlyDictionary<string, HomeMarket> HomeMarketTable() => HomeMarkets.Defaults();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AStockTheCatalogueDoesNotList_IsAdded_AndTheExplorerFindsItAfterwards()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Now);
        using var system = harness.AsSystem();
        harness.Figi.ByIsin[JapanTobacco] = [new FigiListing("BBG000000001", "JAPAN TOBACCO INC", "2914", "JT", "Common Stock", "Equity")];

        var result = await Lookup(harness).Handle(new LookupInstrument(" jp3726800000 "), Ct);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Key.ShouldBe(JapanTobacco);
        result.Value.AssetClass.ShouldBe("stock");
        await using var db = harness.NewContext();
        var stored = await db.MarketInstruments.SingleAsync(i => i.Key == JapanTobacco, Ct);
        stored.IsActive.ShouldBeTrue();
        stored.Country.ShouldBe("JP");
        (await db.BrokerCatalog.SingleAsync(b => b.InstrumentId == stored.Id, Ct)).Source.ShouldBe(Isin.SourceName);

        var found = await new SearchInstrumentsHandler(harness.NewContext(), harness.Clock, harness.Cache).Handle(new SearchInstruments(JapanTobacco, null, false, 1, 10), Ct);
        found.Value!.Items.Select(i => i.Key).ShouldBe([JapanTobacco]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnIsinAlreadyKnown_IsReturnedAsItIs_WithoutAskingTheSource()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Now);
        using var system = harness.AsSystem();
        await using (var db = harness.NewContext())
        {
            db.MarketInstruments.Add(new MarketInstrument { Key = JapanTobacco, Isin = JapanTobacco, Name = "Ya estaba", AssetClass = AssetClass.Stock, AssetClassOrigin = ClassOrigin.Rule, SearchText = "ya estaba", IsActive = false });
            await db.SaveChangesAsync(Ct);
        }

        var result = await Lookup(harness).Handle(new LookupInstrument(JapanTobacco), Ct);

        result.Value!.Name.ShouldBe("Ya estaba");
        await using var check = harness.NewContext();
        (await check.MarketInstruments.SingleAsync(i => i.Key == JapanTobacco, Ct)).IsActive.ShouldBeTrue();
        (await check.BrokerCatalog.CountAsync(Ct)).ShouldBe(0);
    }

    [Theory]
    [InlineData("JP3726800001", "invalid-isin", ErrorKind.Invalid)]
    [InlineData(null, "invalid-isin", ErrorKind.Invalid)]
    [InlineData("US0378331005", "isin-not-found", ErrorKind.NotFound)] // OpenFIGI knows nothing of it
    [Trait("Category", "Integration")]
    public async Task ABadOrUnknownIsin_IsRefusedWithATechnicalCode_AndNothingIsStored(string? isin, string code, ErrorKind kind)
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Now);
        using var system = harness.AsSystem();

        var result = await Lookup(harness).Handle(new LookupInstrument(isin), Ct);

        result.Kind.ShouldBe(kind);
        result.Code.ShouldBe(code);
        await using var db = harness.NewContext();
        (await db.MarketInstruments.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task OnlyAStockOrAnEtp_IsAdded_NotABondOrAnythingElse()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Now);
        using var system = harness.AsSystem();
        harness.Figi.ByIsin["US0378331005"] = [new FigiListing("BBG000000002", "ALGUNA NOTA", null, "US", "Corporate Bond", "Corp")];

        var result = await Lookup(harness).Handle(new LookupInstrument("US0378331005"), Ct);

        result.Code.ShouldBe("isin-not-supported");
        await using var db = harness.NewContext();
        (await db.MarketInstruments.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnEtpIsAdded_WithoutAKindNobodyStated()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Now);
        using var system = harness.AsSystem();
        harness.Figi.ByIsin["IE00B4L5Y983"] = [new FigiListing("BBG000000003", "ISHARES CORE MSCI WORLD", null, "LN", "ETP", "Equity")];

        var result = await Lookup(harness).Handle(new LookupInstrument("IE00B4L5Y983"), Ct);

        result.Value!.AssetClass.ShouldBe("etp");
        result.Value.EtpKind.ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheDailyLimit_StopsNewAdditions_ButNotAnIsinAlreadyAdded_AndRollsOverAfterADay()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Now);
        using var system = harness.AsSystem();
        harness.Figi.ByIsin[JapanTobacco] = [new FigiListing("BBG000000001", "JAPAN TOBACCO INC", null, "JT", "Common Stock", "Equity")];
        harness.Figi.ByIsin["DE0007164600"] = [new FigiListing("BBG000000004", "SAP SE", null, "GY", "Common Stock", "Equity")];

        (await Lookup(harness, perDay: 1).Handle(new LookupInstrument(JapanTobacco), Ct)).IsSuccess.ShouldBeTrue();
        var second = await Lookup(harness, perDay: 1).Handle(new LookupInstrument("DE0007164600"), Ct);
        var again = await Lookup(harness, perDay: 1).Handle(new LookupInstrument(JapanTobacco), Ct);

        second.Kind.ShouldBe(ErrorKind.Unavailable);
        second.Code.ShouldBe("lookup-limit-reached");
        again.IsSuccess.ShouldBeTrue();

        harness.Clock.Now = Now.AddHours(25);
        (await Lookup(harness, perDay: 1).Handle(new LookupInstrument("DE0007164600"), Ct)).IsSuccess.ShouldBeTrue();
        (await Lookup(harness, perDay: 0).Handle(new LookupInstrument("DE0007164600"), Ct)).IsSuccess.ShouldBeTrue(); // known: no source, no limit
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheWeeklyCatalogueRefresh_DoesNotRetireAnInstrumentAddedByIsin()
    {
        await using var harness = await MarketHarness.CreateAsync(postgres, Now);
        using var system = harness.AsSystem();
        harness.Figi.ByIsin[JapanTobacco] = [new FigiListing("BBG000000001", "JAPAN TOBACCO INC", null, "JT", "Common Stock", "Equity")];
        await Lookup(harness).Handle(new LookupInstrument(JapanTobacco), Ct);
        harness.Xetra.Instruments.Add(new XetraInstrument("XX0000000001", "ACM", "ACME SA", "EUR", "CS"));

        await harness.Refresh.QueueAsync(MarketRunKind.Catalogue, "*", Ct);
        await harness.Processor.ProcessDueAsync(Ct);

        await using var db = harness.NewContext();
        (await db.MarketInstruments.SingleAsync(i => i.Key == JapanTobacco, Ct)).IsActive.ShouldBeTrue();
    }
}

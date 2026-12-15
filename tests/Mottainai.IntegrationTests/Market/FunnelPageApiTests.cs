using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market.Refresh;
using static Mottainai.IntegrationTests.Market.FunnelHarness;

namespace Mottainai.IntegrationTests.Market;

/// <summary>What "En el foco" and the explorer need from the API (INV-8): the fields of a list row, the run's data and ranked regions, the latest attempt, an unranked region, the family's own mark and the explorer's new filters.</summary>
public class FunnelPageApiTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<(TestBrowser Browser, Family Family)> SignInAsync(AuthTestHost host, string name)
    {
        var family = await TenantTestData.CreateFamilyAsync(host.Database, name);
        var browser = host.NewBrowser();
        await host.OpenSessionAsync(browser, family.OwnerUserId, family.TenantId);

        return (browser, family);
    }

    private static async Task RunFunnelAsync(AuthTestHost host)
    {
        var now = DateTimeOffset.UtcNow;
        await SeedAsync(host.Database, now, now.Year - 4, 40, [HomeRegion.US, HomeRegion.Europe]);
        var job = host.Factory.Services.GetServices<IMarketRefreshJob>().OfType<FunnelJob>().Single();
        await job.RunAsync(new MarketRefreshRun { Kind = MarketRunKind.Funnel, Scope = "*", Trigger = MarketRunTrigger.Admin, Status = MarketRunStatus.Running, CreatedAt = now }, Ct);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFocusRow_CarriesWhatTheListDraws_AndTheRunSaysItsDataAndRankedRegions()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await RunFunnelAsync(host);
        var (member, _) = await SignInAsync(host, "fam");
        var top = (await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/focus"))).GetProperty("items")[0].GetProperty("key").GetString()!;
        await using (var db = host.Database.NewContext())
        {
            var instrument = await db.MarketInstruments.SingleAsync(i => i.Key == top, Ct);
            (instrument.DisplayTicker, instrument.LogoUrl) = ("TOP", "https://logos.example.test/top.png");
            await db.SaveChangesAsync(Ct);
        }

        var list = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/focus"));
        var row = list.GetProperty("items")[0];

        row.GetProperty("ticker").GetString().ShouldBe("TOP");
        row.GetProperty("logoUrl").GetString().ShouldBe("https://logos.example.test/top.png");
        var range = row.GetProperty("range");
        range.GetProperty("currency").GetString().ShouldBe("EUR");
        range.GetProperty("pessimistic").GetDecimal().ShouldBeLessThanOrEqualTo(range.GetProperty("base").GetDecimal());
        range.GetProperty("base").GetDecimal().ShouldBeLessThanOrEqualTo(range.GetProperty("optimistic").GetDecimal());
        range.GetProperty("price").GetDecimal().ShouldBeGreaterThan(0);
        row.GetProperty("priceAt").ValueKind.ShouldBe(JsonValueKind.String);
        row.GetProperty("analysis").ValueKind.ShouldBe(JsonValueKind.Null);

        var data = list.GetProperty("data");
        data.GetProperty("rankedRegions").EnumerateArray().Select(r => r.GetString()).ShouldBe(["US", "Europe"]);
        data.GetProperty("parameters").GetProperty("maxNetDebtToEbitda").GetDecimal().ShouldBe(3m);
        data.GetProperty("parameters").GetProperty("focusSize").GetInt32().ShouldBe(30);
        data.GetProperty("pricesAsOf").GetProperty("US").GetProperty("newest").ValueKind.ShouldBe(JsonValueKind.String);
        data.GetProperty("fundamentalsAsOf").GetProperty("Europe").GetProperty("oldest").ValueKind.ShouldBe(JsonValueKind.String);

        var funnel = await TestBrowser.ReadJsonAsync(await member.GetAsync($"/api/market/instruments/{top}/funnel"));
        funnel.GetProperty("data").GetProperty("rankedRegions").GetArrayLength().ShouldBe(2);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAnalysisMark_IsTheFamilysOwn_AndTheRanksAreTheSameForEveryFamily()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await RunFunnelAsync(host);
        var (first, firstFamily) = await SignInAsync(host, "fam-a");
        var (second, _) = await SignInAsync(host, "fam-b");
        var top = (await TestBrowser.ReadJsonAsync(await first.GetAsync("/api/market/focus"))).GetProperty("items")[0].GetProperty("key").GetString()!;
        using (host.Database.AsTenant(firstFamily.TenantId))
        {
            await using var db = host.Database.NewContext();
            var instrument = await db.MarketInstruments.SingleAsync(i => i.Key == top, Ct);
            db.InstrumentAnalyses.Add(new InstrumentAnalysis
            {
                InstrumentId = instrument.Id, Version = 1, SchemaVersion = 1, Language = "en", Sections = "{\"summary\":\"s\"}", Context = "{}", AssetClass = AssetClass.Stock,
                McpClient = "test", Origin = ChangeOrigin.Mcp, CreatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync(Ct);
        }

        var mine = await TestBrowser.ReadJsonAsync(await first.GetAsync("/api/market/focus"));
        var theirs = await TestBrowser.ReadJsonAsync(await second.GetAsync("/api/market/focus"));

        mine.GetProperty("items")[0].GetProperty("analysis").GetProperty("outOfDate").GetBoolean().ShouldBeFalse();
        theirs.GetProperty("items")[0].GetProperty("analysis").ValueKind.ShouldBe(JsonValueKind.Null);
        mine.GetProperty("items").EnumerateArray().Select(i => (i.GetProperty("key").GetString(), i.GetProperty("rank").GetInt32()))
            .ShouldBe(theirs.GetProperty("items").EnumerateArray().Select(i => (i.GetProperty("key").GetString(), i.GetProperty("rank").GetInt32())));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheRunsAnswer_TellsAFailedAttemptFromNoAttempt_AndListsTheIndexesThatHaveMembers()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var (member, _) = await SignInAsync(host, "fam");
        var before = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/runs"));
        before.GetProperty("lastAttempt").ValueKind.ShouldBe(JsonValueKind.Null);

        await RunFunnelAsync(host);
        var failedAt = DateTimeOffset.UtcNow.AddMinutes(5);
        await using (var db = host.Database.NewContext())
        {
            db.MarketRefreshRuns.Add(new MarketRefreshRun
            {
                Kind = MarketRunKind.Funnel, Scope = "*", Trigger = MarketRunTrigger.Scheduled, Status = MarketRunStatus.Failed, CreatedAt = failedAt.AddMinutes(-1), FinishedAt = failedAt, ErrorCode = "unexpected-Boom",
            });
            db.IndexMemberships.Add(new IndexMembership { InstrumentId = (await db.MarketInstruments.FirstAsync(Ct)).Id, IndexKey = "ibex35", Source = "test", AsOf = failedAt });
            await db.SaveChangesAsync(Ct);
        }

        var after = await member.GetAsync("/api/market/runs");
        var text = await after.Content.ReadAsStringAsync(Ct);
        var runs = JsonDocument.Parse(text).RootElement;

        runs.GetProperty("runs").GetArrayLength().ShouldBe(1);
        runs.GetProperty("lastAttempt").GetProperty("status").GetString().ShouldBe("Failed");
        runs.GetProperty("indexKeys").EnumerateArray().Select(k => k.GetString()).ShouldBe(["ibex35"]);
        text.ShouldNotContain("Boom"); // the code of the failure stays with the administrator
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AStockOfARegionTheRunDoesNotRank_SaysSo_AndAnEtfIsJustNotEvaluated()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await RunFunnelAsync(host);
        var (member, _) = await SignInAsync(host, "fam");
        await using (var db = host.Database.NewContext())
        {
            db.MarketInstruments.Add(new MarketInstrument { Key = "tokyo-stock", Name = "Tokyo stock", AssetClass = AssetClass.Stock, AssetClassOrigin = ClassOrigin.Rule, Region = HomeRegion.Japan, SearchText = "tokyo", IsActive = true });
            db.MarketInstruments.Add(new MarketInstrument { Key = "world-etf", Name = "World ETF", AssetClass = AssetClass.Etp, AssetClassOrigin = ClassOrigin.Rule, SearchText = "world", IsActive = true });
            await db.SaveChangesAsync(Ct);
        }

        var tokyo = await member.GetAsync("/api/market/instruments/tokyo-stock/funnel");
        tokyo.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TestBrowser.ReadJsonAsync(tokyo)).GetProperty("title").GetString().ShouldBe("region-not-ranked");
        (await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/instruments/world-etf/funnel"))).GetProperty("title").GetString().ShouldBe("not-evaluated");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheExplorerFilters_ByRegionSectorAndIndustry_BeforeTheCounts_AndRefusesWhatIsNotAKey()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await RunFunnelAsync(host);
        var (member, _) = await SignInAsync(host, "fam");
        await using (var db = host.Database.NewContext())
        {
            // co-001 is a Europe technology stock: give it an industry.
            var software = await db.InstrumentClassifications.SingleAsync(c => c.InstrumentId == db.MarketInstruments.Single(i => i.Key == "co-001").Id, Ct);
            software.IndustryKey = "software";
            db.MarketInstruments.Add(new MarketInstrument { Key = "world-etf", Name = "World ETF", AssetClass = AssetClass.Etp, AssetClassOrigin = ClassOrigin.Rule, SearchText = "world", IsActive = true });
            await db.SaveChangesAsync(Ct);
        }

        async Task<JsonElement> Page(string query) => await TestBrowser.ReadJsonAsync(await member.GetAsync($"/api/market/instruments?size=100&{query}"));

        var unfiltered = (await Page("")).GetProperty("counts");
        unfiltered.GetProperty("stock").GetInt32().ShouldBeGreaterThanOrEqualTo(40); // plus the family fixture's own stock, which has no region
        unfiltered.GetProperty("etp").GetInt32().ShouldBe(1);

        var europe = await Page("region=Europe");
        europe.GetProperty("counts").GetProperty("all").GetInt32().ShouldBe(20);
        europe.GetProperty("counts").GetProperty("etp").GetInt32().ShouldBe(0); // non-stocks drop out: the chips still add up to "all"
        europe.GetProperty("counts").EnumerateObject().Where(c => c.Name != "all").Sum(c => c.Value.GetInt32()).ShouldBe(20);

        (await Page("sector=technology")).GetProperty("counts").GetProperty("all").GetInt32().ShouldBe(10);
        (await Page("region=US&sector=technology")).GetProperty("counts").GetProperty("all").GetInt32().ShouldBe(0);
        var industry = await Page("industry=software");
        industry.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("key").GetString()).ShouldBe(["co-001"]);

        foreach (var (query, code) in new[] { ("region=Mars", "invalid-region"), ("region=europe", "invalid-region"), ("sector=nonsense", "invalid-sector"), ("industry=nonsense", "invalid-industry"), ("sector=health&industry=software", "invalid-industry") })
        {
            var response = await member.GetAsync($"/api/market/instruments?{query}");
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, query);
            (await TestBrowser.ReadJsonAsync(response)).GetProperty("title").GetString().ShouldBe(code);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task InFocus_IsTheGlobalListWithItsCapPerSector_AndTheCardsCarryTheirPlaceInIt()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var (member, _) = await SignInAsync(host, "fam");
        await RunFunnelAsync(host);
        var list = (await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/focus"))).GetProperty("items").EnumerateArray().ToList();

        var focused = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/instruments?size=100&inFocus=true"));

        // 40 ranked stocks but only 20 in the list: five of each of the four sectors, not "the best 30 global ranks".
        focused.GetProperty("counts").GetProperty("all").GetInt32().ShouldBe(20);
        focused.GetProperty("counts").GetProperty("stock").GetInt32().ShouldBe(20);
        var places = focused.GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("key").GetString()!, i => i.GetProperty("focus").GetProperty("rank").GetInt32());
        places.ShouldBe(list.ToDictionary(i => i.GetProperty("key").GetString()!, i => i.GetProperty("rank").GetInt32()), ignoreOrder: true);
        focused.GetProperty("items")[0].GetProperty("focus").GetProperty("runId").GetGuid().ShouldBe((await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/focus"))).GetProperty("run").GetProperty("id").GetGuid());

        var all = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/instruments?size=100"));
        all.GetProperty("items").EnumerateArray().Count(i => i.TryGetProperty("focus", out var focus) && focus.ValueKind == JsonValueKind.Object).ShouldBe(20);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task BeforeTheFirstRun_InFocusIsEmpty_NotAnError()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var (member, _) = await SignInAsync(host, "fam");
        await SeedAsync(host.Database, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.Year - 4, 5, [HomeRegion.US]);

        var page = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/instruments?inFocus=true"));

        page.GetProperty("total").GetInt32().ShouldBe(0);
        page.GetProperty("items").GetArrayLength().ShouldBe(0);
    }
}

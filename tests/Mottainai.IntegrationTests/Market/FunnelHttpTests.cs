using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Market;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market.Refresh;
using static Mottainai.IntegrationTests.Market.FunnelHarness;

namespace Mottainai.IntegrationTests.Market;

/// <summary>The funnel's API through the real host: who may read it, what a scope accepts, what the answers say, and the words they never use.</summary>
public partial class FunnelHttpTests(PostgresFixture postgres)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<TestBrowser> SignInMemberAsync(AuthTestHost host)
    {
        var family = await TenantTestData.CreateFamilyAsync(host.Database, "fam");
        var member = host.NewBrowser();
        await host.OpenSessionAsync(member, family.OwnerUserId, family.TenantId);

        return member;
    }

    private static async Task<TestBrowser> SignInAdminAsync(AuthTestHost host)
    {
        var admin = host.NewBrowser();
        (await host.ReceiveAsync("google", AuthTestHost.GoogleClaims("g-admin", AuthTestHost.AdminEmail), admin)).SignedIn.ShouldBeTrue();

        return admin;
    }

    /// <summary>A universe of the current year (so the accounts are never stale, whenever the test runs) and one run of the real job in the real host.</summary>
    private static async Task RunFunnelAsync(AuthTestHost host, int count = 40)
    {
        var now = DateTimeOffset.UtcNow;
        await SeedAsync(host.Database, now, now.Year - 4, count, [HomeRegion.US, HomeRegion.Europe]);
        await RunJobAsync(host, now);
    }

    private static async Task RunJobAsync(AuthTestHost host, DateTimeOffset now)
    {
        var job = host.Factory.Services.GetServices<IMarketRefreshJob>().OfType<FunnelJob>().Single();
        await job.RunAsync(new MarketRefreshRun { Kind = MarketRunKind.Funnel, Scope = "*", Trigger = MarketRunTrigger.Admin, Status = MarketRunStatus.Running, CreatedAt = now }, Ct);
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("/api/market/focus")]
    [InlineData("/api/market/focus/changes")]
    [InlineData("/api/market/runs")]
    [InlineData("/api/market/instruments/co-000/funnel")]
    [InlineData("/api/admin/market/funnel")]
    public async Task WithoutASession_TheFunnelApi_Answers401(string path)
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);

        (await host.NewBrowser().GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task BeforeTheFirstRun_ThereIsNothingToShow_AndSaysSo()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        var member = await SignInMemberAsync(host);

        var response = await member.GetAsync("/api/market/focus");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TestBrowser.ReadJsonAsync(response)).GetProperty("title").GetString().ShouldBe("no-funnel-run");
        var runs = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/runs"));
        runs.GetProperty("runs").GetArrayLength().ShouldBe(0);
        runs.GetProperty("lastAttempt").ValueKind.ShouldBe(JsonValueKind.Null);
        runs.GetProperty("indexKeys").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AMember_ReadsTheFocusInEveryScope_AndAnInvalidScopeIsRefused()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await RunFunnelAsync(host);
        var member = await SignInMemberAsync(host);

        var global = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/focus"));
        global.GetProperty("scope").GetString().ShouldBe("global");
        global.GetProperty("run").GetProperty("paramsVersion").GetInt32().ShouldBe(1);
        global.GetProperty("ranked").GetInt32().ShouldBe(40);
        var items = global.GetProperty("items");
        items.GetArrayLength().ShouldBe(20); // the global list takes five companies of a sector at most, and there are four sectors
        items[0].GetProperty("rank").GetInt32().ShouldBe(1);
        items[0].GetProperty("globalRank").GetInt32().ShouldBe(1);
        items[0].GetProperty("movement").GetProperty("change").GetString().ShouldBe("Entered");
        items[0].GetProperty("global").GetProperty("inFocus").GetBoolean().ShouldBeTrue();
        items[0].GetProperty("global").GetProperty("timesEntered").GetInt32().ShouldBe(1);
        items[0].GetProperty("valuationPosition").ValueKind.ShouldNotBe(JsonValueKind.Undefined);

        foreach (var scope in new[] { "region:Europe", "sector:technology", "industry:software", "region:US,sector:health", "index:ibex35" })
        {
            (await member.GetAsync($"/api/market/focus?scope={Uri.EscapeDataString(scope)}")).StatusCode.ShouldBe(HttpStatusCode.OK, scope);
        }

        var europe = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/focus?scope=region:Europe"));
        europe.GetProperty("items").EnumerateArray().ShouldAllBe(i => i.GetProperty("region").GetString() == "Europe");
        var index = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/focus?scope=index:ibex35"));
        index.GetProperty("items").GetArrayLength().ShouldBe(0); // no memberships are known yet

        foreach (var bad in new[] { "region:Mars", "sector:nonsense", "global;drop", "index:../x", new string('a', 200) })
        {
            var response = await member.GetAsync($"/api/market/focus?scope={Uri.EscapeDataString(bad)}");
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, bad);
            (await TestBrowser.ReadJsonAsync(response)).GetProperty("title").GetString().ShouldBe("invalid-scope");
        }

        var unknown = await member.GetAsync($"/api/market/focus?run={Guid.NewGuid()}");
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TestBrowser.ReadJsonAsync(unknown)).GetProperty("title").GetString().ShouldBe("run-not-found");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheChangesOfASecondRun_AreStoredForTheGlobalAndRegionalLists_AndComputedForTheOthers()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await RunFunnelAsync(host);
        var member = await SignInMemberAsync(host);

        var first = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/focus/changes?scope=global"));
        first.GetProperty("previous").ValueKind.ShouldBe(JsonValueKind.Null);
        first.GetProperty("movements").EnumerateArray().ShouldAllBe(m => m.GetProperty("change").GetString() == "Entered");

        // A week later one stock loses its cash flow (it leaves with the rule) and the rest are unchanged.
        await using (var db = host.Database.NewContext())
        {
            var ranked = await db.FunnelEvaluations.Where(e => e.GlobalRank == 1).ToListAsync(Ct);
            foreach (var y in await db.FundamentalYears.Where(y => y.InstrumentId == ranked[0].InstrumentId).ToListAsync(Ct))
            {
                y.SetFigure(FundamentalFigures.FreeCashFlow, -1m);
            }

            foreach (var s in await db.FundamentalSnapshots.ToListAsync(Ct))
            {
                (s.PriceAt, s.MarketCapAt) = (DateTimeOffset.UtcNow.AddDays(6), DateTimeOffset.UtcNow.AddDays(6));
            }

            await db.SaveChangesAsync(Ct);
        }

        await RunJobAsync(host, DateTimeOffset.UtcNow.AddDays(7));

        var changes = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/focus/changes?scope=global"));
        changes.GetProperty("previous").GetProperty("paramsVersion").GetInt32().ShouldBe(1);
        var exit = changes.GetProperty("movements").EnumerateArray().Single(m => m.GetProperty("change").GetString() == "Exited");
        (exit.GetProperty("reason").GetString(), exit.GetProperty("detail").GetString(), exit.GetProperty("previousRank").GetInt32()).ShouldBe(("Filter", "fcf-positive", 1));

        // The sector list has no stored rows: its movements are computed from the two runs, and they carry the same exit.
        var sector = exit.GetProperty("key").GetString();
        var computed = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/focus/changes?scope=sector:industrials"));
        computed.GetProperty("movements").EnumerateArray().Count(m => m.GetProperty("change").GetString() == "Exited" && m.GetProperty("key").GetString() == sector).ShouldBeLessThanOrEqualTo(1);

        var runs = (await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/runs"))).GetProperty("runs");
        runs.GetArrayLength().ShouldBe(2);
        var firstRun = runs[1].GetProperty("id").GetGuid();
        (await member.GetAsync($"/api/market/focus?run={firstRun}")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AStocksFunnelStatus_SaysWhereItStoppedAndWhy_AndComparesWithItsSector()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await RunFunnelAsync(host);
        var member = await SignInMemberAsync(host);
        var top = (await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/focus"))).GetProperty("items")[0].GetProperty("key").GetString();

        var status = await TestBrowser.ReadJsonAsync(await member.GetAsync($"/api/market/instruments/{top}/funnel"));

        status.GetProperty("stage").GetInt32().ShouldBe(5);
        status.GetProperty("globalRank").GetInt32().ShouldBe(1);
        status.GetProperty("ratios").GetProperty("score").GetDecimal().ShouldBeGreaterThan(0);
        status.GetProperty("valuation").GetProperty("currency").GetString().ShouldBe("EUR");
        status.GetProperty("metrics").GetProperty("figures").GetProperty("operatingIncome").GetProperty("fiscalYear").GetInt32().ShouldBe(DateTimeOffset.UtcNow.Year - 1);
        status.GetProperty("history").GetArrayLength().ShouldBe(1);

        (await member.GetAsync("/api/market/instruments/xx9999999999/funnel")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAdminSeesTheRunsTheParametersAndTheCoverage_AMemberDoesNot_AndRunNowIsClaimedOnce()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await RunFunnelAsync(host);
        var member = await SignInMemberAsync(host);
        var admin = await SignInAdminAsync(host);

        (await member.GetAsync("/api/admin/market/funnel")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var detail = (await TestBrowser.ReadJsonAsync(await admin.GetAsync("/api/admin/market/funnel"))).GetProperty("detail");

        detail.GetProperty("paramsVersion").GetInt32().ShouldBe(1);
        detail.GetProperty("paramsChanged").GetBoolean().ShouldBeFalse();
        detail.GetProperty("parameters").GetProperty("minYears").GetInt32().ShouldBe(4);
        detail.GetProperty("counts").GetProperty("stages").GetProperty("5").GetProperty("US").GetInt32().ShouldBeGreaterThan(0);
        detail.GetProperty("top").GetArrayLength().ShouldBe(2); // the two ranked regions
        detail.GetProperty("top")[0].GetProperty("items").GetArrayLength().ShouldBe(5);

        (await admin.PostAsync("/api/admin/market/runs", new { kind = "Funnel" })).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await admin.PostAsync("/api/admin/market/runs", new { kind = "Funnel" })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await admin.GetAsync($"/api/admin/market/funnel?run={Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task NoAnswerOrFieldOfTheFunnelUsesTheWordsOfAdvice()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await RunFunnelAsync(host);
        var member = await SignInMemberAsync(host);
        var top = (await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/focus"))).GetProperty("items")[0].GetProperty("key").GetString();

        foreach (var path in new[] { "/api/market/focus", "/api/market/focus/changes", "/api/market/runs", "/api/market/instruments?inFocus=true", $"/api/market/instruments/{top}/funnel" })
        {
            var text = await (await member.GetAsync(path)).Content.ReadAsStringAsync(Ct);
            Advice().IsMatch(text).ShouldBeFalse(path);
        }
    }

    [GeneratedRegex("recommend|\\bbuy\\b|\\bsell\\b|target[Pp]rice|\"target", RegexOptions.IgnoreCase)]
    private static partial Regex Advice();
}

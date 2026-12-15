using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market.Refresh;
using static Mottainai.IntegrationTests.Market.FunnelHarness;

namespace Mottainai.IntegrationTests.Market;

/// <summary>The warning checks' API through the real host: who may read it, what it answers, the filters of the focus and the search, the administrator's view and the risk-free reference.</summary>
public partial class ChecksHttpTests(PostgresFixture postgres)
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

    /// <summary>A universe of the current year and the two jobs run for real in the host: the funnel, then the checks (the funnel queued them; the worker is off, so the test runs it).</summary>
    private static async Task RunBothAsync(AuthTestHost host, int count = 40, bool checks = true)
    {
        var now = DateTimeOffset.UtcNow;
        await SeedAsync(host.Database, now, now.Year - 4, count, [HomeRegion.US, HomeRegion.Europe]);
        var jobs = host.Factory.Services.GetServices<IMarketRefreshJob>().ToList();
        await jobs.OfType<FunnelJob>().Single().RunAsync(new MarketRefreshRun { Kind = MarketRunKind.Funnel, Scope = "*", Trigger = MarketRunTrigger.Admin, Status = MarketRunStatus.Running, CreatedAt = now }, Ct);
        if (checks)
        {
            await jobs.OfType<CheckJob>().Single().RunAsync(new MarketRefreshRun { Kind = MarketRunKind.Checks, Scope = "*", Trigger = MarketRunTrigger.Admin, Status = MarketRunStatus.Running, CreatedAt = now }, Ct);
        }
    }

    [Theory]
    [Trait("Category", "Integration")]
    [InlineData("/api/market/instruments/co-000/checks")]
    [InlineData("/api/admin/market/checks")]
    public async Task WithoutASession_TheChecksApi_Answers401(string path)
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);

        (await host.NewBrowser().GetAsync(path)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AMember_ReadsTheChecksOfAStock_WithTheirFiguresAndTheLiveOrderTiming()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await RunBothAsync(host);
        var member = await SignInMemberAsync(host);

        var json = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/instruments/co-000/checks"));

        var checks = json.GetProperty("checks").EnumerateArray().ToList();
        checks.Select(c => c.GetProperty("key").GetString()).ShouldBe(CheckKeys.All.Where(k => k != CheckKeys.Origin).Append(CheckKeys.Origin).Where(k => checks.Any(c => c.GetProperty("key").GetString() == k)));
        checks.ShouldAllBe(c => c.GetProperty("question").GetString() != null && c.GetProperty("level").GetString() != null);
        var margin = checks.Single(c => c.GetProperty("key").GetString() == CheckKeys.NetDebtEbitda);
        margin.GetProperty("level").GetString().ShouldBe("Ok");
        margin.GetProperty("figures").GetProperty("ratio").GetDecimal().ShouldBeLessThan(1m);
        json.GetProperty("summary").GetProperty("total").GetProperty("noData").GetInt32().ShouldBeGreaterThan(0); // no history, no revenue
        json.GetProperty("paramsVersion").GetInt32().ShouldBe(1);
        json.GetProperty("funnelRun").ValueKind.ShouldBe(JsonValueKind.String);
        // The seeded stock has no home market, so there are no hours; the reminder is always there.
        json.GetProperty("beforeOrder").EnumerateArray().Select(l => l.GetProperty("key").GetString()).ShouldBe(["hours-unavailable", "core-satellite"]);
        json.GetProperty("reference").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AStockWithNoStoredChecks_IsComputedOnTheFirstRead_AndAnUnknownOrNonStockKeyIsNotFound()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await RunBothAsync(host, 12, checks: false);
        Guid etp;
        await using (var db = host.Database.NewContext())
        {
            (await db.InstrumentChecks.CountAsync(Ct)).ShouldBe(0);
            var instrument = new MarketInstrument { Key = "etf-1", Isin = "XX9999999999", Name = "etf", AssetClass = AssetClass.Etp, AssetClassOrigin = ClassOrigin.Rule, SearchText = "etf", IsActive = true };
            db.MarketInstruments.Add(instrument);
            await db.SaveChangesAsync(Ct);
            etp = instrument.Id;
        }

        var member = await SignInMemberAsync(host);

        var json = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/instruments/co-001/checks"));
        json.GetProperty("checks").GetArrayLength().ShouldBeGreaterThan(10);
        await using (var db = host.Database.NewContext())
        {
            (await db.InstrumentChecks.CountAsync(c => c.RunId == null, Ct)).ShouldBeGreaterThan(10);
        }

        var notStock = await member.GetAsync("/api/market/instruments/etf-1/checks");
        notStock.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TestBrowser.ReadJsonAsync(notStock)).GetProperty("title").GetString().ShouldBe("checks-not-available");
        (await member.GetAsync("/api/market/instruments/xx9999999999/checks")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        etp.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheFocusAndTheSearch_ShowTheCounts_AndTheFiltersHideWhatHasAnAlert()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await RunBothAsync(host);
        var member = await SignInMemberAsync(host);
        var focus = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/focus?scope=region:Europe"));
        var top = focus.GetProperty("items")[0].GetProperty("key").GetString()!;
        var shownBefore = focus.GetProperty("items").GetArrayLength();
        focus.GetProperty("items")[0].GetProperty("checks").GetProperty("total").GetProperty("alerts").GetInt32().ShouldBe(0);
        focus.GetProperty("hiddenByFilter").GetInt32().ShouldBe(0);

        // An alert in the debt question of the best company of the region.
        await using (var db = host.Database.NewContext())
        {
            var row = await db.InstrumentChecks.SingleAsync(c => c.CheckKey == CheckKeys.NetDebtEbitda && db.MarketInstruments.Any(i => i.Id == c.InstrumentId && i.Key == top), Ct);
            row.Level = nameof(CheckLevel.Alert);
            await db.SaveChangesAsync(Ct);
        }

        var all = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/focus?scope=region:Europe"));
        all.GetProperty("items")[0].GetProperty("checks").GetProperty("perQuestion").GetProperty("debt").GetProperty("alerts").GetInt32().ShouldBe(1);
        var allItems = all.GetProperty("items").EnumerateArray().ToList();
        foreach (var (filter, hidden) in new[]
        {
            ("noAlerts", allItems.Count(i => i.GetProperty("checks").GetProperty("total").GetProperty("alerts").GetInt32() > 0)),
            ("noDebtAlerts", allItems.Count(i => i.GetProperty("checks").GetProperty("perQuestion").GetProperty("debt").GetProperty("alerts").GetInt32() > 0)),
        })
        {
            var filtered = await TestBrowser.ReadJsonAsync(await member.GetAsync($"/api/market/focus?scope=region:Europe&{filter}=true"));
            hidden.ShouldBeGreaterThanOrEqualTo(1, filter);
            filtered.GetProperty("hiddenByFilter").GetInt32().ShouldBe(hidden, filter);
            filtered.GetProperty("items").GetArrayLength().ShouldBe(shownBefore - hidden, filter);
            filtered.GetProperty("items").EnumerateArray().ShouldNotContain(i => i.GetProperty("key").GetString() == top);
            // Ranks stay as they are: the first company left keeps the rank it had.
            var first = filtered.GetProperty("items")[0];
            first.GetProperty("rank").GetInt32().ShouldBe(allItems.Single(i => i.GetProperty("key").GetString() == first.GetProperty("key").GetString()).GetProperty("rank").GetInt32());
        }

        var search = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/instruments?q=co-&type=stock&size=100"));
        search.GetProperty("total").GetInt32().ShouldBe(40);
        search.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("key").GetString() == top).GetProperty("checks").GetProperty("total").GetProperty("alerts").GetInt32().ShouldBe(1);
        foreach (var filter in new[] { "noAlerts", "noDebtAlerts" })
        {
            var filtered = await TestBrowser.ReadJsonAsync(await member.GetAsync($"/api/market/instruments?q=co-&type=stock&size=100&{filter}=true"));
            filtered.GetProperty("total").GetInt32().ShouldBeLessThanOrEqualTo(39, filter);
            filtered.GetProperty("items").EnumerateArray().ShouldNotContain(i => i.GetProperty("key").GetString() == top);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheInitialScreen_IsStoredApartFromTheChecks_AnswersWithNineCriteria_AndASecondRunWritesNothing()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await RunBothAsync(host);
        var member = await SignInMemberAsync(host);

        var json = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/instruments/co-000/checks"));

        var screen = json.GetProperty("screen");
        screen.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("key").GetString()).ShouldBe(ScreenKeys.All);
        var counts = screen.GetProperty("counts");
        new[] { "met", "notMet", "noData", "notApplicable" }.Sum(k => counts.GetProperty(k).GetInt32()).ShouldBe(9);
        // The seeded stocks have no history, revenue or equity: the criteria that need them are without data, and none of them is counted as met.
        counts.GetProperty("noData").GetInt32().ShouldBeGreaterThan(0);
        screen.GetProperty("lines").EnumerateArray().Where(l => l.GetProperty("outcome").GetString() == "NoData").ShouldAllBe(l => l.GetProperty("reason").ValueKind == JsonValueKind.String);

        DateTimeOffset first;
        await using (var db = host.Database.NewContext())
        {
            (await db.InstrumentScreens.CountAsync(Ct)).ShouldBe(40);
            // A criterion is never a check: the screen's keys that are not checks do not appear among the stored ones.
            (await db.InstrumentChecks.CountAsync(c => c.CheckKey == ScreenKeys.MarketCap || c.CheckKey == ScreenKeys.FcfPositive, Ct)).ShouldBe(0);
            first = await db.InstrumentScreens.MaxAsync(s => s.ComputedAt, Ct);
        }

        var jobs = host.Factory.Services.GetServices<IMarketRefreshJob>().ToList();
        await Task.Delay(50, Ct);
        await jobs.OfType<CheckJob>().Single().RunAsync(new MarketRefreshRun { Kind = MarketRunKind.Checks, Scope = "*", Trigger = MarketRunTrigger.Admin, Status = MarketRunStatus.Running, CreatedAt = DateTimeOffset.UtcNow }, Ct);

        await using (var db = host.Database.NewContext())
        {
            (await db.InstrumentScreens.MaxAsync(s => s.ComputedAt, Ct)).ShouldBe(first);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheExplorerFilter_MeetsTheInitialScreen_KeepsOnlyStocksWithAllNineMet_AndNeverTouchesTheAlertFilters()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await RunBothAsync(host);
        var member = await SignInMemberAsync(host);

        // The seeded stocks lack data for some criterion, so none meets the screen yet.
        (await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/instruments?q=co-&type=stock&size=100&screen=met"))).GetProperty("total").GetInt32().ShouldBe(0);

        Guid chosen;
        await using (var db = host.Database.NewContext())
        {
            var rows = await db.InstrumentScreens.OrderBy(s => s.InstrumentId).Take(2).ToListAsync(Ct);
            (rows[0].Met, rows[0].NotMet, rows[0].NoData, rows[0].NotApplicable) = (9, 0, 0, 0);
            // A bank-shaped row (five met, four that do not apply) is never "met": the method is not made for banks and insurers.
            (rows[1].Met, rows[1].NotMet, rows[1].NoData, rows[1].NotApplicable) = (5, 0, 0, 4);
            chosen = rows[0].InstrumentId;
            await db.SaveChangesAsync(Ct);
        }

        var key = await ReadKeyAsync(host, chosen);
        var filtered = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/instruments?q=co-&type=stock&size=100&screen=met"));
        filtered.GetProperty("total").GetInt32().ShouldBe(1);
        var card = filtered.GetProperty("items")[0];
        card.GetProperty("key").GetString().ShouldBe(key);
        card.GetProperty("screen").GetProperty("met").GetInt32().ShouldBe(9);

        // The chips still add up, and another value is refused.
        var all = await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/instruments?q=co-&type=stock&size=100"));
        all.GetProperty("total").GetInt32().ShouldBe(40);
        all.GetProperty("items").EnumerateArray().Where(i => i.GetProperty("screen").ValueKind == JsonValueKind.Object).ShouldNotBeEmpty();
        (await member.GetAsync("/api/market/instruments?screen=nonsense")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await member.GetAsync("/api/market/instruments?screen=")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task<string> ReadKeyAsync(AuthTestHost host, Guid id)
    {
        await using var db = host.Database.NewContext();

        return await db.MarketInstruments.Where(i => i.Id == id).Select(i => i.Key).SingleAsync(Ct);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAdminSeesTheThresholdsTheCountsAndTheGaps_SetsTheReference_AndAMemberCannot()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await RunBothAsync(host);
        var member = await SignInMemberAsync(host);
        var admin = await SignInAdminAsync(host);

        (await member.GetAsync("/api/admin/market/checks")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await member.PutAsync("/api/admin/market/checks/reference", new { rate = 0.025, label = "x", asOf = DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var json = await TestBrowser.ReadJsonAsync(await admin.GetAsync("/api/admin/market/checks"));
        json.GetProperty("parameters").GetProperty("debtAlert").GetDecimal().ShouldBe(3m);
        json.GetProperty("paramsVersion").GetInt32().ShouldBe(1);
        json.GetProperty("paramsChanged").GetBoolean().ShouldBeFalse();
        json.GetProperty("reference").ValueKind.ShouldBe(JsonValueKind.Null);
        json.GetProperty("runs").GetArrayLength().ShouldBe(1);
        json.GetProperty("runs")[0].GetProperty("evaluated").GetInt32().ShouldBe(40);
        json.GetProperty("counts").EnumerateArray().ShouldContain(c => c.GetProperty("check").GetString() == CheckKeys.FcfYears && c.GetProperty("level").GetString() == "Ok");
        json.GetProperty("noDataReasons").EnumerateArray().ShouldContain(r => r.GetProperty("check").GetString() == CheckKeys.MarginTrend && r.GetProperty("reason").GetString() == "no-revenue");
        json.GetProperty("mostAffected").GetArrayLength().ShouldBe(20);

        var today = DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        foreach (var bad in new object[]
        {
            new { rate = 5.0, label = "too high", asOf = today },
            new { rate = 0.025, label = " ", asOf = today },
            new { rate = 0.025, label = "future", asOf = DateTime.UtcNow.AddDays(3).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) },
            new { rate = 0.025, label = "ancient", asOf = DateTime.UtcNow.AddYears(-5).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) },
        })
        {
            (await admin.PutAsync("/api/admin/market/checks/reference", bad)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        (await admin.PutAsync("/api/admin/market/checks/reference", new { rate = 0.025, label = "Letras del Tesoro 12 meses", asOf = today })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var after = await TestBrowser.ReadJsonAsync(await admin.GetAsync("/api/admin/market/checks"));
        after.GetProperty("reference").GetProperty("rate").GetDecimal().ShouldBe(0.025m);
        after.GetProperty("reference").GetProperty("label").GetString().ShouldBe("Letras del Tesoro 12 meses");
        (await TestBrowser.ReadJsonAsync(await member.GetAsync("/api/market/instruments/co-000/checks"))).GetProperty("reference").GetProperty("rate").GetDecimal().ShouldBe(0.025m);

        // The funnel run queued the checks already: "Run now" is refused while one is waiting.
        (await admin.PostAsync("/api/admin/market/runs", new { kind = "Checks" })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await using (var db = host.Database.NewContext())
        {
            (await db.MarketRefreshRuns.CountAsync(r => r.Kind == MarketRunKind.Checks && r.Status == MarketRunStatus.Queued && r.Trigger == MarketRunTrigger.Scheduled, Ct)).ShouldBe(1);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task NoAnswerOrFieldOfTheChecksUsesTheWordsOfAdvice()
    {
        await using var host = await AuthTestHost.CreateAsync(postgres);
        await RunBothAsync(host);
        var member = await SignInMemberAsync(host);

        foreach (var path in new[] { "/api/market/instruments/co-000/checks", "/api/market/focus", "/api/market/instruments?q=co-&type=stock" })
        {
            var text = await (await member.GetAsync(path)).Content.ReadAsStringAsync(Ct);
            Advice().IsMatch(text).ShouldBeFalse(path);
        }
    }

    [GeneratedRegex("recommend|\\bbuy\\b|\\bsell\\b|target|suitable|\"verdict|\"grade", RegexOptions.IgnoreCase)]
    private static partial Regex Advice();
}

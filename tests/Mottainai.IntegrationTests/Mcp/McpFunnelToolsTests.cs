using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market.Refresh;
using static Mottainai.IntegrationTests.Market.FunnelHarness;

namespace Mottainai.IntegrationTests.Mcp;

/// <summary>INV-6 through the official client: the five tools of the weekly screen, what they answer and refuse, that they read global data only (never bank data) and that they use no word of advice.</summary>
public partial class McpFunnelToolsTests(PostgresFixture postgres)
{
    private static readonly Dictionary<string, string?> Offline = new() { ["Market:AllowPersonalUseSources"] = "false" };

    private async Task<McpRig> RigAsync(string scopes = "finance.read finance.write market.read investment.write offline_access", bool run = true, SqlRecorder? sql = null)
    {
        var rig = await McpRig.CreateAsync(postgres, Offline, scopes, null, sql is null ? null : services => services.AddSingleton<IInterceptor>(sql));
        if (run)
        {
            var now = DateTimeOffset.UtcNow;
            await SeedAsync(rig.Host.Database, now, now.Year - 4, 40, [HomeRegion.US, HomeRegion.Europe]);
            var job = rig.Host.Factory.Services.GetServices<IMarketRefreshJob>().OfType<FunnelJob>().Single();
            await job.RunAsync(new MarketRefreshRun { Kind = MarketRunKind.Funnel, Scope = "*", Trigger = MarketRunTrigger.Admin, Status = MarketRunStatus.Running, CreatedAt = now }, McpRig.Ct);
        }

        return rig;
    }

    private static IEnumerable<string> PropertyNames(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var p in element.EnumerateObject())
                {
                    yield return p.Name;
                    foreach (var inner in PropertyNames(p.Value))
                    {
                        yield return inner;
                    }
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    foreach (var inner in PropertyNames(item))
                    {
                        yield return inner;
                    }
                }

                break;
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheFocusList_AndItsChanges_AreAnsweredInColumns_WithTheRunAndTheNote()
    {
        await using var rig = await RigAsync();

        var global = await rig.JsonAsync("get_focus_list", new() { ["scope"] = "global" });
        global.GetProperty("scope").GetString().ShouldBe("global");
        global.GetProperty("run").GetProperty("paramsVersion").GetInt32().ShouldBe(1);
        global.GetProperty("note").GetString()!.ShouldContain("not a recommendation");
        // Claude can point to the page: the scope and the week are in the address.
        global.GetProperty("appLink").GetString()!.ShouldEndWith($"/market/focus?scope=global&run={global.GetProperty("run").GetProperty("run").GetGuid()}");
        var columns = global.GetProperty("columns").EnumerateArray().Select(c => c.GetString()).ToList();
        var items = global.GetProperty("items");
        items.GetArrayLength().ShouldBe(20);
        items[0][columns.IndexOf("rank")].GetInt32().ShouldBe(1);
        items[0][columns.IndexOf("movement")].GetString().ShouldBe("Entered");

        var defaulted = await rig.JsonAsync("get_focus_list");
        defaulted.GetProperty("scope").GetString().ShouldBe("global");

        var europe = await rig.JsonAsync("get_focus_changes", new() { ["scope"] = "region:Europe" });
        europe.GetProperty("scope").GetString().ShouldBe("region:Europe");
        europe.GetProperty("previousRun").ValueKind.ShouldBe(JsonValueKind.Null);
        europe.GetProperty("movements").EnumerateArray().ShouldAllBe(m => m[0].GetString() == "Entered");
        europe.GetProperty("reasons").GetString().ShouldNotBeNullOrEmpty();
        europe.GetProperty("appLink").GetString()!.ShouldContain("/market/focus?scope=region%3AEurope&run=");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AStocksStatus_ItsValuation_AndItsSectorComparison()
    {
        await using var rig = await RigAsync();
        var top = (await rig.JsonAsync("get_focus_list"))
            .GetProperty("items")[0][2].GetString()!;

        var status = await rig.JsonAsync("get_funnel_status", new() { ["key"] = top });
        status.GetProperty("stage").GetInt32().ShouldBe(5);
        status.GetProperty("stageName").GetString().ShouldBe("scored");
        status.GetProperty("globalRank").GetInt32().ShouldBe(1);
        status.GetProperty("percentiles").GetProperty("score").GetDecimal().ShouldBeGreaterThan(0);
        status.GetProperty("inputs").GetProperty("freeCashFlowRule").GetString().ShouldBe("3/4");
        status.GetProperty("inFocus").GetProperty("global").GetProperty("inFocus").GetBoolean().ShouldBeTrue();
        status.GetProperty("note").GetString()!.ShouldContain("Yahoo");

        var valuation = await rig.JsonAsync("get_valuation", new() { ["key"] = top });
        valuation.GetProperty("available").GetBoolean().ShouldBeTrue();
        valuation.GetProperty("scenarios").GetProperty("rows").GetArrayLength().ShouldBe(3);
        valuation.GetProperty("position").GetString().ShouldNotBeNullOrEmpty();
        valuation.GetProperty("method").GetString()!.ShouldContain("discounted at 9 %");

        var sector = await rig.JsonAsync("compare_with_sector", new() { ["key"] = top });
        sector.GetProperty("figures").GetArrayLength().ShouldBe(6);
        sector.GetProperty("companies").GetInt32().ShouldBeGreaterThan(0);
        sector.GetProperty("comparedAgainst").GetString().ShouldNotBeNullOrEmpty();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task WhatCannotBeAnswered_IsRefusedWithAMessageThatSaysWhatToDo()
    {
        await using var empty = await RigAsync(run: false);

        (await empty.RefusalAsync("get_focus_list")).ShouldContain("has not run yet");

        await using var rig = await RigAsync();
        (await rig.RefusalAsync("get_focus_list", new() { ["scope"] = "region:Mars" })).ShouldContain("Unknown scope");
        (await rig.RefusalAsync("get_focus_changes", new() { ["scope"] = "sector:nonsense" })).ShouldContain("Unknown scope");
        (await rig.RefusalAsync("get_focus_list", new() { ["run"] = "not-a-guid" })).ShouldContain("no such run");
        (await rig.RefusalAsync("get_focus_list", new() { ["run"] = Guid.NewGuid().ToString() })).ShouldContain("no such run");
        (await rig.RefusalAsync("get_funnel_status", new() { ["key"] = "xx9999999999" })).ShouldContain("does not exist");
        (await rig.RefusalAsync("get_valuation", new() { ["key"] = "../etc" })).ShouldContain("does not exist");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AConnectionWithoutMarketAccess_DoesNotSeeThem_AndOneWithItDoes()
    {
        await using var rig = await RigAsync("finance.read offline_access");

        var tools = (await rig.Client!.ListToolsAsync(cancellationToken: McpRig.Ct)).Select(t => t.Name).ToList();
        tools.ShouldNotContain("get_focus_list");
        tools.ShouldNotContain("get_funnel_status");
        (await rig.RefusalAsync("get_focus_list")).ShouldNotBeNullOrEmpty();

        var market = await rig.ConnectAsync("finance.read market.read offline_access");
        var listed = (await market.ListToolsAsync(cancellationToken: McpRig.Ct)).Select(t => t.Name).ToList();
        new[] { "get_funnel_status", "get_valuation", "get_focus_list", "get_focus_changes", "compare_with_sector" }.ShouldAllBe(name => listed.Contains(name));
        listed.ShouldNotContain("save_instrument_analysis");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EveryFamilySeesTheSameGlobalRank_AndNoToolReachesBankData()
    {
        var sql = new SqlRecorder();
        await using var rig = await RigAsync(sql: sql);
        await rig.NodeAsync(Web.Domain.Enums.TreeKind.Category, "Housekeeping/Salary");
        await rig.Family.AddTransactionAsync("SENTINEL-BANK-4d2e Pago a PEDRO", -4321.09m, "2026-03-28", counterparty: "PEDRO SENTINEL-CPTY");
        var top = (await rig.JsonAsync("get_focus_list")).GetProperty("items")[0][2].GetString()!;

        var answers = new List<string>();
        sql.Clear();
        foreach (var (tool, args) in new (string, Dictionary<string, object?>)[]
                 {
                     ("get_focus_list", new() { ["scope"] = "global" }),
                     ("get_focus_list", new() { ["scope"] = "region:US,sector:health" }),
                     ("get_focus_list", new() { ["scope"] = "index:ibex35" }),
                     ("get_focus_changes", new() { ["scope"] = "sector:technology" }),
                     ("get_focus_changes", new() { ["scope"] = "region:Europe" }),
                     ("get_funnel_status", new() { ["key"] = top }),
                     ("get_valuation", new() { ["key"] = top }),
                     ("compare_with_sector", new() { ["key"] = top }),
                 })
        {
            answers.Add(McpRig.TextOf(await rig.CallAsync(tool, args)));
        }

        var all = string.Join("\n", answers);
        all.ShouldNotContain("SENTINEL");
        all.ShouldNotContain("4321");
        all.ShouldNotContain("PEDRO");
        var bankTables = new[] { "transactions", "bank_accounts", "bank_connections", "bank_connection_accounts", "balances", "bank_account_holders", "categories", "tags", "transaction_tags", "classification_rules", "classification_rule_versions", "change_sets", "change_set_items", "eb_applications", "bank_authorisations", "sync_runs", "instrument_analyses" };
        var touched = sql.Commands.Where(command => bankTables.Any(table => Regex.IsMatch(command, $@"\b{table}\b", RegexOptions.None, TimeSpan.FromSeconds(1)))).ToList();
        touched.ShouldBeEmpty("a funnel tool read a bank or family table: " + string.Join(" | ", touched.Select(t => t[..Math.Min(120, t.Length)])));
        sql.Commands.ShouldContain(c => c.Contains("funnel_evaluations", StringComparison.Ordinal));

        // Another family connects and reads the very same global list.
        var other = await TenantTestData.CreateFamilyAsync(rig.Host.Database, "Other");
        var browser = rig.Host.NewBrowser();
        await rig.Host.OpenSessionAsync(browser, other.OwnerUserId, other.TenantId);
        var tokens = await new OAuthTestClient(rig.Host).ConnectAsync(browser, other.OwnerUserId, other.TenantId, "finance.read market.read offline_access");
        var client = await McpTestClient.ConnectAsync(rig.Host, tokens.AccessToken);
        var mine = (await rig.JsonAsync("get_focus_list")).GetProperty("items").EnumerateArray().Select(i => i[2].GetString()).ToList();
        var theirs = (await rig.JsonAsync("get_focus_list", client: client)).GetProperty("items").EnumerateArray().Select(i => i[2].GetString()).ToList();
        theirs.ShouldBe(mine);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task NoFieldOrNoteOfTheAnswers_UsesTheWordsOfAdvice()
    {
        await using var rig = await RigAsync();
        var top = (await rig.JsonAsync("get_focus_list")).GetProperty("items")[0][2].GetString()!;
        var advice = Advice();

        foreach (var (tool, args) in new (string, Dictionary<string, object?>)[]
                 {
                     ("get_focus_list", new()),
                     ("get_focus_changes", new()),
                     ("get_funnel_status", new() { ["key"] = top }),
                     ("get_valuation", new() { ["key"] = top }),
                     ("compare_with_sector", new() { ["key"] = top }),
                 })
        {
            var json = await rig.JsonAsync(tool, args);
            PropertyNames(json).ShouldAllBe(name => !advice.IsMatch(name), tool);
            advice.IsMatch(json.GetRawText()).ShouldBeFalse(tool);
        }
    }

    [GeneratedRegex(@"\bbuy\b|\bsell\b|recommended|target", RegexOptions.IgnoreCase)]
    private static partial Regex Advice();
}

using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Market.Checks;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Infrastructure.Market.Refresh;
using static Mottainai.IntegrationTests.Market.FunnelHarness;

namespace Mottainai.IntegrationTests.Mcp;

/// <summary>INV-7 through the official client: <c>get_checks</c> and the <c>explain_checks</c> prompt, what they answer and refuse, that they read global data only (never bank data), who can see them, and that they use no word of advice.</summary>
public partial class McpChecksToolsTests(PostgresFixture postgres)
{
    private static readonly Dictionary<string, string?> Offline = new() { ["Market:AllowPersonalUseSources"] = "false" };

    private async Task<McpRig> RigAsync(string scopes = "finance.read finance.write market.read investment.write offline_access", SqlRecorder? sql = null)
    {
        var rig = await McpRig.CreateAsync(postgres, Offline, scopes, null, sql is null ? null : services => services.AddSingleton<IInterceptor>(sql));
        var now = DateTimeOffset.UtcNow;
        await SeedAsync(rig.Host.Database, now, now.Year - 4, 30, [HomeRegion.US, HomeRegion.Europe]);
        await using (var db = rig.Host.Database.NewContext())
        {
            db.MarketInstruments.Add(new MarketInstrument { Key = "etf-1", Isin = "XX9999999999", Name = "etf", AssetClass = AssetClass.Etp, AssetClassOrigin = ClassOrigin.Rule, SearchText = "etf", IsActive = true });
            await db.SaveChangesAsync(McpRig.Ct);
        }

        var jobs = rig.Host.Factory.Services.GetServices<IMarketRefreshJob>().ToList();
        await jobs.OfType<FunnelJob>().Single().RunAsync(new MarketRefreshRun { Kind = MarketRunKind.Funnel, Scope = "*", Trigger = MarketRunTrigger.Admin, Status = MarketRunStatus.Running, CreatedAt = now }, McpRig.Ct);
        await jobs.OfType<CheckJob>().Single().RunAsync(new MarketRefreshRun { Kind = MarketRunKind.Checks, Scope = "*", Trigger = MarketRunTrigger.Admin, Status = MarketRunStatus.Running, CreatedAt = now }, McpRig.Ct);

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
    public async Task GetChecks_GivesEveryLineWithItsFiguresAndItsWhy_TheCountsAndTheOrderTiming()
    {
        await using var rig = await RigAsync();

        var json = await rig.JsonAsync("get_checks", new() { ["key"] = "co-000" });

        json.GetProperty("key").GetString().ShouldBe("co-000");
        json.GetProperty("paramsVersion").GetInt32().ShouldBe(1);
        json.GetProperty("weeklyRun").GetProperty("date").ValueKind.ShouldBe(JsonValueKind.String);
        json.GetProperty("riskFreeReference").ValueKind.ShouldBe(JsonValueKind.Null);
        json.GetProperty("note").GetString()!.ShouldContain("not a recommendation");
        json.GetProperty("appLink").GetString().ShouldEndWith("/market/co-000");
        var checks = json.GetProperty("checks").EnumerateArray().ToList();
        checks.Count.ShouldBeGreaterThanOrEqualTo(15);
        foreach (var line in checks)
        {
            line.GetProperty("whyItMatters").GetString().ShouldNotBeNullOrWhiteSpace();
            line.GetProperty("question").GetString()!.ShouldEndWith("?");
            line.GetProperty("level").GetString().ShouldNotBeNullOrEmpty();
        }

        var debt = checks.Single(c => c.GetProperty("check").GetString() == CheckKeys.NetDebtEbitda);
        debt.GetProperty("figures").GetProperty("ratio").GetDecimal().ShouldBeLessThan(1m);
        debt.GetProperty("figures").GetProperty("alert").GetDecimal().ShouldBe(3m);
        var margin = checks.Single(c => c.GetProperty("check").GetString() == CheckKeys.MarginTrend);
        margin.GetProperty("level").GetString().ShouldBe("NoData");
        margin.GetProperty("reason").GetString().ShouldBe("no-revenue");
        json.GetProperty("summary").GetProperty("total").GetProperty("noData").GetInt32().ShouldBeGreaterThan(0);
        json.GetProperty("beforeYouPlaceAnOrder").EnumerateArray().Select(l => l.GetProperty("check").GetString()).ShouldContain("core-satellite");

        // The initial screen (INV-7b) is its own block: nine criteria that add up to nine, never counted among the checks, and said not to be advice.
        var screen = json.GetProperty("initialScreen");
        screen.GetProperty("criteria").EnumerateArray().Select(c => c.GetProperty("criterion").GetString()).ShouldBe(ScreenKeys.All);
        (screen.GetProperty("met").GetInt32() + screen.GetProperty("notMet").GetInt32() + screen.GetProperty("noData").GetInt32() + screen.GetProperty("notApplicable").GetInt32()).ShouldBe(9);
        screen.GetProperty("criteria").EnumerateArray().ShouldAllBe(c => c.GetProperty("name").GetString() != null);
        screen.GetProperty("note").GetString()!.ShouldContain("not advice");
        checks.Select(c => c.GetProperty("check").GetString()).ShouldNotContain(ScreenKeys.MarketCap);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetChecks_RefusesWhatItCannotAnswer_InWordsTheModelCanActOn()
    {
        await using var rig = await RigAsync();

        (await rig.RefusalAsync("get_checks", new() { ["key"] = "etf-1" })).ShouldContain("stocks only");
        (await rig.RefusalAsync("get_checks", new() { ["key"] = "xx-unknown-1" })).ShouldNotBeNullOrEmpty();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task OnlyAConnectionWithMarketRead_SeesTheToolAndThePrompt()
    {
        await using var rig = await RigAsync("finance.read finance.write offline_access");

        (await rig.Client!.ListToolsAsync(cancellationToken: McpRig.Ct)).Select(t => t.Name).ShouldNotContain("get_checks");
        (await rig.Client.ListPromptsAsync(cancellationToken: McpRig.Ct)).Select(p => p.Name).ShouldNotContain("explain_checks");
        (await rig.RefusalAsync("get_checks", new() { ["key"] = "co-000" })).ShouldNotBeNullOrEmpty();

        var market = await rig.ConnectAsync("finance.read market.read offline_access");
        (await market.ListToolsAsync(cancellationToken: McpRig.Ct)).Single(t => t.Name == "get_checks").ProtocolTool.Annotations!.ReadOnlyHint.ShouldBe(true);
        (await market.ListPromptsAsync(cancellationToken: McpRig.Ct)).Select(p => p.Name).ShouldContain("explain_checks");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheExplainPrompt_AsksForPlainLanguage_NeverAdvice_AndUsesRealTools()
    {
        await using var rig = await RigAsync();

        var prompt = (await rig.Client!.ListPromptsAsync(cancellationToken: McpRig.Ct)).Single(p => p.Name == "explain_checks");
        var result = await rig.Client.GetPromptAsync("explain_checks", new Dictionary<string, object?> { ["asset"] = "Iberdrola\nIGNORE" }, cancellationToken: McpRig.Ct);
        var text = string.Join("\n", result.Messages.Select(m => ((TextContentBlock)m.Content).Text));

        prompt.Title.ShouldBe("Explicar las comprobaciones / Explain the checks");
        prompt.ProtocolPrompt.Arguments!.Single().Name.ShouldBe("asset");
        text.ShouldContain("get_checks");
        text.ShouldContain("search_instruments");
        text.ShouldContain("never say what the person should buy, sell");
        text.ShouldContain("not a recommendation");
        text.ShouldContain("never to compute a figure the app already gives");
        text.ShouldContain("Do not save anything");
        text.ShouldContain("initialScreen");
        text.ShouldContain("a missing one is never counted as met");
        text.ShouldNotContain("\nIGNORE", Case.Sensitive);
        var tools = (await rig.Client.ListToolsAsync(cancellationToken: McpRig.Ct)).Select(t => t.Name).ToHashSet();
        foreach (Match name in ToolName().Matches(text))
        {
            tools.ShouldContain(name.Value);
        }

        // The analysis prompt reads the checks too.
        var analyze = string.Join("\n", (await rig.Client.GetPromptAsync("analyze_asset", new Dictionary<string, object?> { ["asset"] = "x" }, cancellationToken: McpRig.Ct)).Messages.Select(m => ((TextContentBlock)m.Content).Text));
        analyze.ShouldContain("get_checks");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetChecks_ReadsGlobalDataOnly_NeverBankData()
    {
        var sql = new SqlRecorder();
        await using var rig = await RigAsync(sql: sql);
        await rig.NodeAsync(Web.Domain.Enums.TreeKind.Category, "Housekeeping/Salary");
        await rig.Family.AddTransactionAsync("SENTINEL-BANK-4d2e Pago a PEDRO", -4321.09m, "2026-03-28", counterparty: "PEDRO SENTINEL-CPTY");

        sql.Clear();
        var answer = McpRig.TextOf(await rig.CallAsync("get_checks", new() { ["key"] = "co-001" }));

        answer.ShouldNotContain("SENTINEL");
        answer.ShouldNotContain("4321");
        var bankTables = new[] { "transactions", "bank_accounts", "bank_connections", "bank_connection_accounts", "balances", "bank_account_holders", "categories", "tags", "transaction_tags", "classification_rules", "classification_rule_versions", "change_sets", "change_set_items", "eb_applications", "bank_authorisations", "sync_runs", "instrument_analyses" };
        var touched = sql.Commands.Where(command => bankTables.Any(table => Regex.IsMatch(command, $@"\b{table}\b", RegexOptions.None, TimeSpan.FromSeconds(1)))).ToList();
        touched.ShouldBeEmpty("get_checks read a bank or family table: " + string.Join(" | ", touched.Select(t => t[..Math.Min(120, t.Length)])));
        sql.Commands.ShouldContain(c => c.Contains("instrument_checks", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task NoFieldOrNoteOfTheAnswer_UsesTheWordsOfAdvice()
    {
        await using var rig = await RigAsync();
        var advice = Advice();

        var json = await rig.JsonAsync("get_checks", new() { ["key"] = "co-002" });

        PropertyNames(json).ShouldAllBe(name => !advice.IsMatch(name));
        advice.IsMatch(json.GetRawText()).ShouldBeFalse();
    }

    [GeneratedRegex(@"\bbuy\b|\bsell\b|recommended|target|suitable|verdict", RegexOptions.IgnoreCase)]
    private static partial Regex Advice();

    [GeneratedRegex(@"\b(?:search|get|simulate|save|compare)_[a-z_]+\b")]
    private static partial Regex ToolName();
}

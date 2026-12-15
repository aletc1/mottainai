using System.Reflection;
using ModelContextProtocol.Server;
using Mottainai.Web.Mcp;

namespace Mottainai.UnitTests.Mcp;

/// <summary>The tool catalogue is classified and consistent: a tool nobody classified would otherwise fail closed at run time, and the instructions must not name tools that do not exist.</summary>
public class McpToolCatalogueTests
{
    private static readonly List<(string Name, McpServerToolAttribute Tool, McpAccessAttribute? Access)> Tools =
    [
        .. typeof(McpAccessAttribute).Assembly.GetTypes()
            .Where(t => t.GetCustomAttribute<McpServerToolTypeAttribute>() is not null)
            .SelectMany(t => t.GetMethods())
            .Select(m => (Method: m, Tool: m.GetCustomAttribute<McpServerToolAttribute>()))
            .Where(x => x.Tool is not null)
            .Select(x => (x.Tool!.Name!, x.Tool, x.Method.GetCustomAttribute<McpAccessAttribute>())),
    ];

    private static readonly string[] MayFetch = ["get_instrument", "get_price_history", "get_fundamentals", "simulate_investment"];

    private static readonly string[] InvestmentTools = ["search_instruments", "get_instrument", "get_price_history", "get_fundamentals", "get_filing_sections", "simulate_investment", "get_saved_analysis", "save_instrument_analysis",
        "get_funnel_status", "get_valuation", "get_focus_list", "get_focus_changes", "compare_with_sector", "get_checks"];

    [Fact]
    public void EveryToolHasANameAndAnAccessLevel()
    {
        Tools.Count.ShouldBe(39);
        Tools.ShouldAllBe(t => !string.IsNullOrEmpty(t.Name) && t.Access != null);
        Tools.Select(t => t.Name).Distinct().Count().ShouldBe(Tools.Count);
    }

    [Fact]
    public void ReadOnlyTools_AreNotWrites_AndWriteTools_AreDestructive_NeverBoth()
    {
        foreach (var (name, tool, access) in Tools)
        {
            if (McpAccessRules.IsWrite(access!.Access))
            {
                tool.ReadOnly.ShouldBeFalse(name);
                tool.Destructive.ShouldBeTrue(name);
            }
            else
            {
                tool.ReadOnly.ShouldBeTrue(name);
                tool.Destructive.ShouldBeFalse(name);
            }

            // Only the market tools that may load from a market source say so; everything else reads and writes the family's own data.
            tool.OpenWorld.ShouldBe(MayFetch.Contains(name), name);
        }
    }

    [Fact]
    public void TheInvestmentTools_AreTheOnesWithTheMarketScopes_AndTheFinanceToolsNeverShareThem()
    {
        foreach (var (name, _, access) in Tools)
        {
            var investment = access!.Access is McpAccess.MarketRead or McpAccess.InvestmentWrite;
            investment.ShouldBe(InvestmentTools.Contains(name), name);
        }

        Tools.Single(t => t.Name == "save_instrument_analysis").Access!.Access.ShouldBe(McpAccess.InvestmentWrite);
        InvestmentTools.Except(["save_instrument_analysis"]).ShouldAllBe(n => Tools.Single(t => t.Name == n).Access!.Access == McpAccess.MarketRead);
    }

    [Fact]
    public void ThePromptsAreClassifiedToo()
    {
        McpCatalogue.Prompts.ShouldContainKeyAndValue("analyze_asset", McpAccess.MarketRead);
        McpCatalogue.Prompts.ShouldContainKeyAndValue("explain_checks", McpAccess.MarketRead);
    }

    [Fact]
    public void TheCatalogueMapMatchesTheAttributes_SoTheListFilterNeverTrustsTheSdkHints()
    {
        McpCatalogue.Tools.Count.ShouldBe(Tools.Count);
        foreach (var (name, _, access) in Tools)
        {
            McpCatalogue.Tools[name].ShouldBe(access!.Access, name);
        }
    }

    [Fact]
    public void NoToolReachesWhatIsOutOfScope()
    {
        var names = Tools.Select(t => t.Name).ToList();
        names.ShouldNotContain(n => n.Contains("connector") || n.Contains("member") || n.Contains("invit") || n.Contains("sync") || n.Contains("merge") || n.Contains("key"));

        // Deleting is out of scope for a connection, with one named exception: a dashboard card is configuration (a saved way of looking at the data), not data.
        names.Where(n => n.Contains("delete")).ShouldBe(["delete_dashboard_card"]);
    }

    [Fact]
    public void TheInstructions_OnlyNameToolsThatExist_AndStayShort()
    {
        var names = Tools.Select(t => t.Name).ToHashSet();
        var mentioned = System.Text.RegularExpressions.Regex.Matches(McpGuidance.Text, @"\b[a-z]+(?:_[a-z]+)+\b").Select(m => m.Value).Distinct();

        foreach (var word in mentioned)
        {
            names.ShouldContain(word, $"the instructions mention {word}");
        }

        McpGuidance.Text.Length.ShouldBeLessThan(4_000);
    }

    [Fact]
    public void EveryRefusalCodeTheToolsRaise_HasAMessage()
    {
        foreach (var code in new[]
                 {
                     "not-for-mcp", "write-access-needed", "both-or-neither", "path-not-found", "invalid-selection", "invalid-change", "nothing-to-change", "change-set-expired", "change-set-too-large",
                     "invalid-rule", "duplicate-name", "node-protected", "cycle", "invalid-card", "card-not-found", "card-limit",
                     "market-access-needed", "investment-write-needed", "unknown-prompt", "instrument-not-found", "invalid-range", "intraday-not-available", "invalid-basis", "invalid-currency",
                     "invalid-type", "not-a-company", "invalid-page", "invalid-simulation", "no-history", "analysis-not-found", "analysis-invalid-sections", "analysis-invalid-language", "analysis-unknown-field",
                     "analysis-verdict-field", "analysis-section-missing", "analysis-section-invalid", "analysis-section-too-long", "analysis-mark-invalid", "analysis-mark-without-text", "analysis-too-large", "analysis-save-conflict",
                     "invalid-scope", "no-funnel-run", "run-not-found", "not-evaluated", "no-filing", "section-not-found", "invalid-part", "invalid-query", "checks-not-available",
                 })
        {
            McpRefusals.Messages.ShouldContainKey(code);
        }
    }

    [Fact]
    public void EveryAccessLevel_HasARefusalMessage()
    {
        foreach (var access in Enum.GetValues<McpAccess>().Where(a => a != McpAccess.Read))
        {
            McpRefusals.Messages.ShouldContainKey(McpAccessRules.RefusalCode(access));
        }
    }

    [Fact]
    public void TheFunnelTools_ReadStoredResultsOnly_AndNeverUseTheWordsOfAdvice()
    {
        var funnel = new[] { "get_funnel_status", "get_valuation", "get_focus_list", "get_focus_changes", "compare_with_sector", "get_checks" };
        var advice = new System.Text.RegularExpressions.Regex(@"\bbuy\b|\bsell\b|recommended|target|forecast price", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        foreach (var name in funnel)
        {
            var (_, tool, access) = Tools.Single(t => t.Name == name);
            access!.Access.ShouldBe(McpAccess.MarketRead, name);
            tool.OpenWorld.ShouldBe(false, name); // a stored result: no source is ever called
            advice.IsMatch(Description(name)).ShouldBeFalse(name);
        }
    }

    private static string Description(string tool) =>
        typeof(McpAccessAttribute).Assembly.GetTypes()
            .Where(t => t.GetCustomAttribute<McpServerToolTypeAttribute>() is not null)
            .SelectMany(t => t.GetMethods())
            .Single(m => m.GetCustomAttribute<McpServerToolAttribute>()?.Name == tool)
            .GetCustomAttribute<System.ComponentModel.DescriptionAttribute>()!.Description;
}

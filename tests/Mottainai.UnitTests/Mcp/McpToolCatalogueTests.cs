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

    [Fact]
    public void EveryToolHasANameAndAnAccessLevel()
    {
        Tools.Count.ShouldBe(25);
        Tools.ShouldAllBe(t => !string.IsNullOrEmpty(t.Name) && t.Access != null);
        Tools.Select(t => t.Name).Distinct().Count().ShouldBe(Tools.Count);
    }

    [Fact]
    public void ReadTools_AreReadOnly_AndWriteTools_AreDestructive_NeverBoth()
    {
        foreach (var (name, tool, access) in Tools)
        {
            if (access!.Access == McpAccess.Read)
            {
                tool.ReadOnly.ShouldBeTrue(name);
                tool.Destructive.ShouldBeFalse(name);
            }
            else
            {
                tool.ReadOnly.ShouldBeFalse(name);
                tool.Destructive.ShouldBeTrue(name);
            }

            tool.OpenWorld.ShouldBeFalse(name);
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
        foreach (var code in new[] { "not-for-mcp", "write-access-needed", "both-or-neither", "path-not-found", "invalid-selection", "invalid-change", "nothing-to-change", "change-set-expired", "change-set-too-large", "invalid-rule", "duplicate-name", "node-protected", "cycle", "invalid-card", "card-not-found", "card-limit" })
        {
            McpRefusals.Messages.ShouldContainKey(code);
        }
    }
}

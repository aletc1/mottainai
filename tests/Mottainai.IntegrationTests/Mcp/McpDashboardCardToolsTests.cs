using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Mcp;

/// <summary>Claude can set up, change and delete the family's own home-page cards, and nothing else: it names categories and tags by path, the application checks everything, and a card moves no movement.</summary>
public class McpDashboardCardToolsTests(PostgresFixture postgres)
{
    private static Dictionary<string, object?> NewCard(string title, params object[] rows) => new() { ["title"] = title, ["rows"] = rows };

    private static object Row(string label, string? category = null, string? tag = null, string? sign = null) =>
        new { label, categoryPath = category, tagPath = tag, sign };

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ACardIsCreatedByPath_ListedWithItsTotals_ChangedAndDeleted_WithNoMovementTouched()
    {
        await using var rig = await McpRig.CreateAsync(postgres);
        var taxes = await rig.NodeAsync(TreeKind.Category, "Housekeeping/Taxes");
        var tag = await rig.NodeAsync(TreeKind.Tag, "Casa");
        var tax = await rig.Family.AddTransactionAsync("TGSS", -250m, "2026-03-02", counterparty: "TGSS");
        await rig.Family.AddTransactionAsync("Other", -40m, "2026-03-03");
        await rig.ClassifyAsync(taxes, [tax], tag);

        var created = await rig.JsonAsync("create_dashboard_card", NewCard("Casa", Row("Taxes", category: "Housekeeping/Taxes"), Row("Tagged out", tag: "Casa", sign: "debit")));
        var id = created.GetProperty("id").GetGuid();
        var listed = await rig.JsonAsync("list_dashboard_cards", new() { ["from"] = "2026-03-01", ["to"] = "2026-03-31" });

        var card = listed.GetProperty("cards").EnumerateArray().Single();
        card.GetProperty("id").GetGuid().ShouldBe(id);
        card.GetProperty("title").GetString().ShouldBe("Casa");
        var rows = card.GetProperty("rows").EnumerateArray().ToList();
        rows[0].GetProperty("categoryPath").GetString().ShouldBe("Housekeeping/Taxes");
        rows[1].GetProperty("tagPath").GetString().ShouldBe("Casa");
        rows.Select(r => r.GetProperty("totals")[0].GetProperty("total").GetDecimal()).ShouldBe([-250m, -250m]);
        card.GetProperty("overlapCount").GetInt32().ShouldBe(1); // the same movement is in both rows
        card.GetProperty("showAllTime").GetBoolean().ShouldBeTrue();
        rows[0].GetProperty("allTimeTotals")[0].GetProperty("total").GetDecimal().ShouldBe(-250m); // the whole history, beside the period

        (await rig.JsonAsync("update_dashboard_card", new() { ["id"] = id, ["title"] = "Mi casa" })).GetProperty("updated").GetBoolean().ShouldBeTrue();
        await rig.JsonAsync("update_dashboard_card", new() { ["id"] = id, ["rows"] = new[] { Row("Only taxes", category: "Housekeeping/Taxes") } });
        var changed = (await rig.JsonAsync("list_dashboard_cards", new() { ["from"] = "2026-03-01", ["to"] = "2026-03-31" })).GetProperty("cards")[0];
        changed.GetProperty("title").GetString().ShouldBe("Mi casa");
        changed.GetProperty("rows").GetArrayLength().ShouldBe(1);

        await rig.JsonAsync("update_dashboard_card", new() { ["id"] = id, ["showAllTime"] = false });
        var quiet = (await rig.JsonAsync("list_dashboard_cards", new() { ["from"] = "2026-03-01", ["to"] = "2026-03-31" })).GetProperty("cards")[0];
        quiet.GetProperty("showAllTime").GetBoolean().ShouldBeFalse();
        quiet.GetProperty("rows")[0].GetProperty("allTimeTotals").GetArrayLength().ShouldBe(0);
        quiet.GetProperty("rows").GetArrayLength().ShouldBe(1); // the setting alone left the rows as they were

        (await rig.JsonAsync("delete_dashboard_card", new() { ["id"] = id })).GetProperty("deleted").GetBoolean().ShouldBeTrue();
        (await rig.JsonAsync("list_dashboard_cards")).GetProperty("cards").GetArrayLength().ShouldBe(0);
        (await rig.Family.QueryAsync(db => db.Transactions.CountAsync(McpRig.Ct))).ShouldBe(2);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ABadCard_IsRefusedInWordsAModelCanActOn()
    {
        await using var rig = await McpRig.CreateAsync(postgres);
        await rig.NodeAsync(TreeKind.Category, "Housekeeping/Taxes");

        (await rig.RefusalAsync("create_dashboard_card", NewCard("No rows"))).ShouldContain("1 to 12 rows");
        (await rig.RefusalAsync("create_dashboard_card", NewCard("No node", Row("a")))).ShouldContain("categoryPath or tagPath");
        (await rig.RefusalAsync("create_dashboard_card", NewCard("Bad sign", Row("a", category: "Housekeeping/Taxes", sign: "sideways")))).ShouldContain("net, debit or credit");
        (await rig.RefusalAsync("create_dashboard_card", NewCard("Nowhere", Row("a", category: "Nope/Nothing")))).ShouldContain("Nope/Nothing");
        (await rig.RefusalAsync("update_dashboard_card", new() { ["id"] = Guid.NewGuid(), ["title"] = "x" })).ShouldContain("list_dashboard_cards");
        (await rig.RefusalAsync("update_dashboard_card", new() { ["id"] = Guid.NewGuid() })).ShouldContain("the all-time setting");
        (await rig.RefusalAsync("delete_dashboard_card", new() { ["id"] = Guid.NewGuid() })).ShouldContain("does not exist");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AReadOnlyConnection_CanListCards_ButNotChangeThem()
    {
        await using var write = await McpRig.CreateAsync(postgres);
        await write.NodeAsync(TreeKind.Category, "Housekeeping/Taxes");
        await write.JsonAsync("create_dashboard_card", NewCard("Casa", Row("Taxes", category: "Housekeeping/Taxes")));
        await using var read = await McpRig.CreateAsync(postgres, scopes: "finance.read");

        (await read.JsonAsync("list_dashboard_cards")).GetProperty("cards").GetArrayLength().ShouldBe(0); // another family's rig: nothing of the first one's
        (await read.RefusalAsync("create_dashboard_card", NewCard("x", Row("a", category: "Housekeeping/Taxes")))).ShouldContain("write access", Case.Insensitive);
        (await read.RefusalAsync("delete_dashboard_card", new() { ["id"] = Guid.NewGuid() })).ShouldContain("write access", Case.Insensitive);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EveryCall_IsAudited_WithoutTheTitleOrTheLabels()
    {
        await using var rig = await McpRig.CreateAsync(postgres);
        await rig.NodeAsync(TreeKind.Category, "Housekeeping/Taxes");

        var created = await rig.JsonAsync("create_dashboard_card", NewCard("Top secret title", Row("Top secret label", category: "Housekeeping/Taxes")));
        await rig.JsonAsync("delete_dashboard_card", new() { ["id"] = created.GetProperty("id").GetGuid() });

        var entries = await rig.Family.QueryAsync(db => db.AuditLog.Where(a => a.Action.StartsWith("dashboard.card.") || a.Action == "mcp.tool.called").ToListAsync(McpRig.Ct));
        entries.Select(e => e.Action).ShouldContain("dashboard.card.created");
        entries.Select(e => e.Action).ShouldContain("dashboard.card.deleted");
        entries.Where(e => e.Action == "mcp.tool.called").Select(e => e.Details ?? "").ShouldContain(d => d.Contains("create_dashboard_card"));
        entries.ShouldAllBe(e => !(e.Details ?? "").Contains("secret", StringComparison.OrdinalIgnoreCase));
        JsonDocument.Parse(entries.Single(e => e.Action == "dashboard.card.created").Details!).RootElement.GetProperty("origin").GetString().ShouldBe("Mcp");
    }
}

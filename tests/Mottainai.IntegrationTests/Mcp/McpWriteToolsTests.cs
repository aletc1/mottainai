using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Mcp;

/// <summary>The write tools: trees apply at once, everything that moves movements is propose, apply, undo; scope, quota, size and expiry are enforced.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class McpWriteToolsTests(PostgresFixture postgres)
{
    private static readonly string[] WriteTools =
    [
        "create_category", "update_category", "create_tag", "update_tag", "propose_reclassification", "create_rule", "update_rule", "disable_rule", "apply_change_set", "undo_change_set",
        "create_dashboard_card", "update_dashboard_card", "delete_dashboard_card",
    ];

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static Dictionary<string, object?> Reclassify(Guid[] ids, string category, params string[] tags) =>
        new() { ["transactionIds"] = ids, ["setCategoryPath"] = category, ["addTagPaths"] = tags };

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AWriteConnection_SeesTheWriteTools_AllMarkedDestructive_AndTheReadOnesToo()
    {
        await using var rig = await McpRig.CreateAsync(postgres);

        var tools = await rig.Client!.ListToolsAsync(cancellationToken: McpRig.Ct);

        tools.Select(t => t.Name).ShouldBe(
            [.. WriteTools, "search_transactions", "get_transaction", "get_category_tree", "get_tag_tree", "spending_summary", "category_evolution", "list_rules", "get_rule", "preview_rule", "list_accounts", "list_change_sets", "list_dashboard_cards"],
            ignoreOrder: true);
        tools.Where(t => WriteTools.Contains(t.Name)).ShouldAllBe(t => t.ProtocolTool.Annotations!.DestructiveHint == true && t.ProtocolTool.Annotations.ReadOnlyHint != true);
        tools.Where(t => !WriteTools.Contains(t.Name)).ShouldAllBe(t => t.ProtocolTool.Annotations!.ReadOnlyHint == true);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AReadOnlyConnection_CannotCallAWriteTool_EvenByName_AndNothingChanges()
    {
        await using var rig = await McpRig.CreateAsync(postgres, scopes: "finance.read");
        var tx = await rig.Family.AddTransactionAsync("Pago", -10m);

        foreach (var tool in WriteTools)
        {
            var refusal = await rig.RefusalAsync(tool, new() { ["path"] = "Nope", ["id"] = Guid.NewGuid() });
            refusal.ShouldContain("write access", Case.Insensitive, tool);
        }

        (await rig.RefusalAsync("propose_reclassification", Reclassify([tx], "Housekeeping"))).ShouldContain("write access", Case.Insensitive);
        (await rig.Family.QueryAsync(db => Task.FromResult(db.ChangeSets.Count()))).ShouldBe(0);
        (await rig.Family.QueryAsync(db => Task.FromResult(db.Categories.Any(c => c.Name == "Nope")))).ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheTreeTools_ApplyAtOnce_AreIdempotent_AndMoveNoMovement()
    {
        await using var rig = await McpRig.CreateAsync(postgres);
        var tx = await rig.Family.AddTransactionAsync("Pago", -10m);

        var created = await rig.JsonAsync("create_category", new() { ["path"] = "Housekeeping/Salary" });
        var again = await rig.JsonAsync("create_category", new() { ["path"] = "housekeeping/salary" });
        var tag = await rig.JsonAsync("create_tag", new() { ["path"] = "Taxes/Social security", ["color"] = "#112233" });
        var renamed = await rig.JsonAsync("update_category", new() { ["path"] = "Housekeeping/Salary", ["rename"] = "Pay" });
        var moved = await rig.JsonAsync("update_category", new() { ["path"] = "Housekeeping/Pay", ["moveToTopLevel"] = true });
        var styled = await rig.JsonAsync("update_category", new() { ["id"] = created.GetProperty("id").GetGuid(), ["color"] = "#abcdef", ["nature"] = "Fixed" });
        var archived = await rig.JsonAsync("update_tag", new() { ["path"] = "Taxes/Social security", ["archive"] = true });

        created.GetProperty("created").GetBoolean().ShouldBeTrue();
        again.GetProperty("created").GetBoolean().ShouldBeFalse();
        again.GetProperty("id").GetGuid().ShouldBe(created.GetProperty("id").GetGuid());
        tag.GetProperty("path").GetString().ShouldBe("Taxes/Social security");
        renamed.GetProperty("path").GetString().ShouldBe("Housekeeping/Pay");
        moved.GetProperty("path").GetString().ShouldBe("Pay");
        styled.GetProperty("color").GetString().ShouldBe("#abcdef");
        styled.GetProperty("nature").GetString().ShouldBe("Fixed");
        archived.GetProperty("active").GetBoolean().ShouldBeFalse();

        var row = await rig.Family.TransactionAsync(tx);
        row.CategoryId.ShouldBeNull("tree edits never touch a movement");
        (await rig.Family.QueryAsync(db => Task.FromResult(db.ChangeSets.Count()))).ShouldBe(0);
        var audited = await rig.Family.QueryAsync(db => Task.FromResult(db.AuditLog.Where(a => a.Action.StartsWith("tree.node.")).Select(a => a.Details!).ToList()));
        audited.Count.ShouldBeGreaterThanOrEqualTo(6);
        audited.ShouldAllBe(d => JsonDocument.Parse(d).RootElement.GetProperty("origin").GetString() == "Mcp");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task UpdateCategory_Refuses_MoreThanOneChange_AMergeLikeRequest_AndProtectedNodes()
    {
        await using var rig = await McpRig.CreateAsync(postgres);
        await rig.NodeAsync(TreeKind.Category, "Home/Bills");

        (await rig.RefusalAsync("update_category", new() { ["path"] = "Home/Bills", ["rename"] = "X", ["archive"] = true })).ShouldContain("one change per call");
        (await rig.RefusalAsync("update_category", new() { ["path"] = "Home/Bills" })).ShouldContain("one change per call");
        (await rig.RefusalAsync("update_category", new() { ["path"] = "Home/Bills", ["rename"] = "Bad/Name" })).ShouldContain("no \"/\"");
        (await rig.RefusalAsync("update_category", new() { ["path"] = "Home/Missing", ["rename"] = "X" })).ShouldContain("Home/Missing");
        (await rig.RefusalAsync("update_category", new() { ["path"] = "Home/Bills", ["moveToParentPath"] = "Home/Bills" })).ShouldNotBeNullOrEmpty();
        (await rig.RefusalAsync("create_category", new() { ["path"] = "Home/Bills/Water", ["kind"] = "Nonsense" })).ShouldContain("kind");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ProposeReclassification_ChangesNothing_ApplyDoes_UndoRevertsIt()
    {
        await using var rig = await McpRig.CreateAsync(postgres);
        var salary = await rig.NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        await rig.NodeAsync(TreeKind.Tag, "Taxes/Social security");
        var a = await rig.Family.AddTransactionAsync("Transferencia MARIA 1", -900m, "2026-01-28");
        var b = await rig.Family.AddTransactionAsync("Transferencia MARIA 2", -900m, "2026-02-28");
        var other = await rig.Family.AddTransactionAsync("Compra", -20m, "2026-02-01");
        var before = (await rig.Family.TransactionAsync(a)).CategoryId;

        var draft = await rig.JsonAsync("propose_reclassification", Reclassify([a, b], "Housekeeping/Salary", "Taxes/Social security"));

        var set = draft.GetProperty("changeSet");
        var id = set.GetProperty("id").GetGuid();
        set.GetProperty("status").GetString().ShouldBe("Draft");
        set.GetProperty("origin").GetString().ShouldBe("Mcp");
        set.GetProperty("items").GetInt32().ShouldBe(2);
        set.GetProperty("summary").GetRawText().ShouldContain("Housekeeping/Salary");
        draft.GetProperty("sample").GetArrayLength().ShouldBe(2);
        draft.GetProperty("sample")[0].GetProperty("bankText").GetProperty("trust").GetString().ShouldBe("untrusted");
        (await rig.Family.TransactionAsync(a)).CategoryId.ShouldBe(before, "a draft changes no movement");
        (await rig.Family.TagsOfAsync(a)).ShouldBeEmpty();

        var applied = await rig.JsonAsync("apply_change_set", new() { ["id"] = id });
        applied.GetProperty("status").GetString().ShouldBe("Applied");
        applied.GetProperty("skipped").GetInt32().ShouldBe(0);
        var row = await rig.Family.TransactionAsync(a);
        row.CategoryId.ShouldBe(salary);
        row.ManualLocked.ShouldBeTrue();
        (await rig.Family.TagsOfAsync(b)).Count.ShouldBe(1);
        (await rig.Family.TransactionAsync(other)).CategoryId.ShouldNotBe(salary);

        var again = await rig.JsonAsync("apply_change_set", new() { ["id"] = id });
        again.GetProperty("status").GetString().ShouldBe("Applied", "applying twice is harmless");

        var undone = await rig.JsonAsync("undo_change_set", new() { ["id"] = id });
        undone.GetProperty("status").GetString().ShouldBe("Undone");
        (await rig.Family.TransactionAsync(a)).CategoryId.ShouldBe(before);
        (await rig.Family.TagsOfAsync(a)).ShouldBeEmpty();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ProposeReclassification_ByFilter_ResolvesPaths_AndRefusesBadSelections()
    {
        await using var rig = await McpRig.CreateAsync(postgres);
        await rig.NodeAsync(TreeKind.Category, "Housekeeping/Taxes");
        await rig.Family.AddTransactionAsync("TGSS COTIZACION", -250m, "2026-04-02");
        await rig.Family.AddTransactionAsync("TGSS COTIZACION", -250m, "2026-05-02");
        await rig.Family.AddTransactionAsync("Mercadona", -50m, "2026-05-03");

        var draft = await rig.JsonAsync("propose_reclassification", new() { ["text"] = "TGSS", ["from"] = "2026-01-01", ["setCategoryPath"] = "Housekeeping/Taxes" });

        draft.GetProperty("changeSet").GetProperty("items").GetInt32().ShouldBe(2);
        (await rig.RefusalAsync("propose_reclassification", new() { ["setCategoryPath"] = "Housekeeping/Taxes" })).ShouldContain("either transactionIds or a filter");
        (await rig.RefusalAsync("propose_reclassification", new() { ["text"] = "TGSS", ["transactionIds"] = new[] { Guid.NewGuid() }, ["setCategoryPath"] = "Housekeeping/Taxes" })).ShouldContain("either transactionIds or a filter");
        (await rig.RefusalAsync("propose_reclassification", new() { ["text"] = "TGSS" })).ShouldContain("State what to change");
        (await rig.RefusalAsync("propose_reclassification", new() { ["text"] = "TGSS", ["setCategoryPath"] = "Nope/Nope" })).ShouldContain("Nope/Nope");
        (await rig.RefusalAsync("propose_reclassification", new() { ["text"] = "TGSS", ["addTagPaths"] = new[] { "Missing/Tag" } })).ShouldContain("Missing/Tag");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ProposingWhatIsAlreadyTrue_IsAnEmptyResult_NotAnError()
    {
        await using var rig = await McpRig.CreateAsync(postgres);
        var salary = await rig.NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var tx = await rig.Family.AddTransactionAsync("Pago", -10m);
        await rig.ClassifyAsync(salary, [tx]);

        var result = await rig.JsonAsync("propose_reclassification", Reclassify([tx], "Housekeeping/Salary"));

        result.GetProperty("nothingToChange").GetBoolean().ShouldBeTrue();
        result.GetProperty("changeSet").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ADraft_ExpiresAfterItsLifetime_AndCannotBeApplied_NorTooManyRowsProposed()
    {
        await using var rig = await McpRig.CreateAsync(postgres, new Dictionary<string, string?> { ["Classification:DraftLifetime"] = "00:00:01", ["Classification:MaxItemsMcp"] = "2" });
        await rig.NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            ids.Add(await rig.Family.AddTransactionAsync($"Pago {i}", -10m, $"2026-03-0{i + 1}"));
        }

        (await rig.RefusalAsync("propose_reclassification", Reclassify([.. ids], "Housekeeping/Salary"))).ShouldContain("too many movements");

        var untouched = (await rig.Family.TransactionAsync(ids[0])).CategoryId;
        var draft = await rig.JsonAsync("propose_reclassification", Reclassify([.. ids.Take(2)], "Housekeeping/Salary"));
        await Task.Delay(TimeSpan.FromSeconds(2), McpRig.Ct);

        (await rig.RefusalAsync("apply_change_set", new() { ["id"] = draft.GetProperty("changeSet").GetProperty("id").GetGuid() })).ShouldContain("expired");
        (await rig.Family.TransactionAsync(ids[0])).CategoryId.ShouldBe(untouched, "an expired draft changed nothing");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ADraftProposedInTheAppAboveTheMcpLimit_CannotBeAppliedFromAConnection()
    {
        await using var rig = await McpRig.CreateAsync(postgres, new Dictionary<string, string?> { ["Classification:MaxItemsMcp"] = "2" });
        var salary = await rig.NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            ids.Add(await rig.Family.AddTransactionAsync($"Pago {i}", -10m, $"2026-03-0{i + 1}"));
        }

        var proposed = await rig.Family.AskAsync(m => m.Send(
            new ProposeReclassification([.. ids], null, new Web.Application.Classification.ManualChange(salary, null, [], [], false), ChangeOrigin.Ui), McpRig.Ct));

        (await rig.RefusalAsync("apply_change_set", new() { ["id"] = proposed.Value!.Id })).ShouldContain("too large for a connection");
        (await rig.Family.TransactionAsync(ids[0])).CategoryId.ShouldNotBe(salary);

        // The same holds for undoing a large set that was applied in the app.
        (await rig.Family.AskAsync(m => m.Send(new ApplyChangeSet(proposed.Value!.Id, ChangeOrigin.Ui), McpRig.Ct))).IsSuccess.ShouldBeTrue();
        (await rig.RefusalAsync("undo_change_set", new() { ["id"] = proposed.Value!.Id })).ShouldContain("too large for a connection");
        (await rig.Family.TransactionAsync(ids[0])).CategoryId.ShouldBe(salary, "the undo was refused, so the set stays applied");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARuleIsSavedLiveAtOnce_ItsHistoryEffectIsADraft_UpdateAndDisableFollowTheSameShape()
    {
        await using var rig = await McpRig.CreateAsync(postgres);
        var taxes = await rig.NodeAsync(TreeKind.Category, "Housekeeping/Taxes");
        await rig.NodeAsync(TreeKind.Tag, "Taxes/Social security");
        var a = await rig.Family.AddTransactionAsync("TGSS COTIZACION", -250m, "2026-04-02");
        var b = await rig.Family.AddTransactionAsync("TGSS COTIZACION", -250m, "2026-05-02");

        var created = await rig.JsonAsync("create_rule", new()
        {
            ["name"] = "TGSS",
            ["conditions"] = Json("""{"all":[{"field":"text","op":"contains","value":"TGSS"}]}"""),
            ["actions"] = Json("""{"setCategoryPath":"Housekeeping/Taxes","addTagPaths":["Taxes/Social security"]}"""),
        });

        var rule = created.GetProperty("rule");
        var ruleId = rule.GetProperty("id").GetGuid();
        rule.GetProperty("actions").GetProperty("setCategoryPath").GetString().ShouldBe("Housekeeping/Taxes");
        var draft = created.GetProperty("draft").GetProperty("changeSet");
        draft.GetProperty("status").GetString().ShouldBe("Draft");
        draft.GetProperty("items").GetInt32().ShouldBe(2);
        (await rig.Family.TransactionAsync(a)).CategoryId.ShouldNotBe(taxes, "the history waits for apply_change_set");

        await rig.JsonAsync("apply_change_set", new() { ["id"] = draft.GetProperty("id").GetGuid() });
        (await rig.Family.TransactionAsync(b)).CategoryId.ShouldBe(taxes);

        var renamed = await rig.JsonAsync("update_rule", new() { ["id"] = ruleId, ["name"] = "TGSS cotización" });
        renamed.GetProperty("rule").GetProperty("name").GetString().ShouldBe("TGSS cotización");
        renamed.GetProperty("rule").GetProperty("version").GetInt32().ShouldBe(2);
        renamed.GetProperty("rule").GetProperty("actions").GetProperty("addTagPaths")[0].GetString().ShouldBe("Taxes/Social security", "an edit of the name keeps the actions");

        var disabled = await rig.JsonAsync("disable_rule", new() { ["id"] = ruleId });
        disabled.GetProperty("rule").GetProperty("enabled").GetBoolean().ShouldBeFalse();

        var enabled = await rig.JsonAsync("update_rule", new() { ["id"] = ruleId, ["enabled"] = true });
        enabled.GetProperty("rule").GetProperty("enabled").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task UpdatingARuleWithAnIbanCondition_KeepsItsHashedForm_AndTheRuleStillMatches()
    {
        await using var rig = await McpRig.CreateAsync(postgres);
        var salary = await rig.NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        // The host hashes IBANs with its own key (not the harness's), so the movement must carry the host's hash for the rule to recognise it.
        var iban = rig.Host.Factory.Services.GetRequiredService<Web.Application.Abstractions.IIbanHasher>().Hash("ES7921000813610123456789");
        var pay = await rig.Family.AddTransactionAsync("Transferencia MARIA", -900m, "2026-03-28", iban: iban);
        var created = await rig.JsonAsync("create_rule", new()
        {
            ["name"] = "Maria's pay",
            ["conditions"] = Json("""{"all":[{"field":"counterpartyIban","op":"equals","value":{"iban":"ES7921000813610123456789"}}]}"""),
            ["actions"] = Json("""{"setCategoryPath":"Housekeeping/Salary"}"""),
        });
        var ruleId = created.GetProperty("rule").GetProperty("id").GetGuid();

        var renamed = await rig.JsonAsync("update_rule", new() { ["id"] = ruleId, ["name"] = "Maria, monthly pay", ["priority"] = 50 });

        renamed.GetProperty("rule").GetProperty("version").GetInt32().ShouldBe(2);
        renamed.GetProperty("rule").GetProperty("conditions").GetRawText().ShouldNotContain("ES7921000813610123456789");
        renamed.GetProperty("draft").ValueKind.ShouldBe(JsonValueKind.Object);
        var draft = renamed.GetProperty("draft").GetProperty("changeSet");
        draft.GetProperty("items").GetInt32().ShouldBe(1, "the edited rule still matches the movement by its IBAN");
        await rig.JsonAsync("apply_change_set", new() { ["id"] = draft.GetProperty("id").GetGuid() });
        (await rig.Family.TransactionAsync(pay)).CategoryId.ShouldBe(salary);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnInvalidRule_SavesNothing_AndSaysWhere_WithoutEchoingItsValues()
    {
        await using var rig = await McpRig.CreateAsync(postgres);
        var rulesBefore = await rig.Family.QueryAsync(db => Task.FromResult(db.ClassificationRules.Count()));

        var refusal = await rig.RefusalAsync("create_rule", new()
        {
            ["name"] = "Bad",
            ["conditions"] = Json("""{"all":[{"field":"nonsense","op":"contains","value":"secret-counterparty"}]}"""),
            ["actions"] = Json("""{"setCategoryPath":"Does/Not/Exist"}"""),
        });

        refusal.ShouldContain("/");
        refusal.ShouldNotContain("secret-counterparty");
        (await rig.Family.QueryAsync(db => Task.FromResult(db.ClassificationRules.Count()))).ShouldBe(rulesBefore);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnotherFamilysObjects_AreNotFound_ByEveryWriteTool_AndNothingOfTheirsChanges()
    {
        await using var rig = await McpRig.CreateAsync(postgres);
        await using var other = await Classification.ClassificationHarness.CreateAsync(rig.Host.Database, "Other");
        var foreignTx = await other.AddTransactionAsync("FOREIGN", -5m, "2026-05-05");
        var foreignNode = (await other.AskAsync(m => m.Send(new Web.Application.Commands.Trees.CreateNode(TreeKind.Category, null, null, "Foreign/Secret", null, null, null, ChangeOrigin.Ui), McpRig.Ct))).Value!;
        var foreignProposal = (await other.AskAsync(m => m.Send(
            new ProposeReclassification([foreignTx], null, new Web.Application.Classification.ManualChange(foreignNode.Id, null, [], [], false), ChangeOrigin.Ui), McpRig.Ct))).Value!;
        await rig.NodeAsync(TreeKind.Category, "Mine/Cat");

        (await rig.RefusalAsync("update_category", new() { ["id"] = foreignNode.Id, ["rename"] = "Hacked" })).ShouldContain("does not exist");
        var foreignProposalResult = await rig.JsonAsync("propose_reclassification", new() { ["transactionIds"] = new[] { foreignTx }, ["setCategoryPath"] = "Mine/Cat" });
        foreignProposalResult.GetProperty("nothingToChange").GetBoolean().ShouldBeTrue("another family's movements are invisible, so there is nothing to propose");
        (await rig.RefusalAsync("apply_change_set", new() { ["id"] = foreignProposal.Id })).ShouldContain("does not exist");
        (await rig.RefusalAsync("undo_change_set", new() { ["id"] = foreignProposal.Id })).ShouldContain("does not exist");
        (await rig.RefusalAsync("disable_rule", new() { ["id"] = Guid.NewGuid() })).ShouldContain("does not exist");

        (await other.TransactionAsync(foreignTx)).ManualLocked.ShouldBeFalse();
        (await other.QueryAsync(db => Task.FromResult(db.Categories.Single(c => c.Id == foreignNode.Id).Name))).ShouldBe("Secret");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheWriteQuota_RefusesAsAToolError_WithHowLongToWait_AndReadsStayFree()
    {
        await using var rig = await McpRig.CreateAsync(postgres, new Dictionary<string, string?> { ["Mcp:WritesPerMinutePerConnection"] = "2" });

        await rig.JsonAsync("create_tag", new() { ["path"] = "A" });
        await rig.JsonAsync("create_tag", new() { ["path"] = "B" });
        var refusal = await rig.RefusalAsync("create_tag", new() { ["path"] = "C" });
        var read = await rig.CallAsync("get_tag_tree");

        refusal.ShouldContain("wait", Case.Insensitive);
        read.IsError.ShouldNotBe(true);
        (await rig.Family.QueryAsync(db => Task.FromResult(db.Tags.Any(t => t.Name == "C")))).ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task WritesAreAudited_WithTheToolAndOutcome_AndTheChangeSetCarriesOriginMcp()
    {
        await using var rig = await McpRig.CreateAsync(postgres);
        await rig.NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var tx = await rig.Family.AddTransactionAsync("Pago", -10m);
        var draft = await rig.JsonAsync("propose_reclassification", Reclassify([tx], "Housekeeping/Salary"));
        await rig.JsonAsync("apply_change_set", new() { ["id"] = draft.GetProperty("changeSet").GetProperty("id").GetGuid() });

        var calls = await rig.Family.QueryAsync(db => Task.FromResult(db.AuditLog.Where(a => a.Action == "mcp.tool.called").Select(a => a.Details!).ToList()));
        var tools = calls.Select(d => JsonDocument.Parse(d).RootElement.GetProperty("tool").GetString()).ToList();

        tools.ShouldContain("propose_reclassification");
        tools.ShouldContain("apply_change_set");
        (await rig.Family.QueryAsync(db => Task.FromResult(db.ChangeSets.Single().Origin))).ShouldBe(ChangeOrigin.Mcp);
    }
}

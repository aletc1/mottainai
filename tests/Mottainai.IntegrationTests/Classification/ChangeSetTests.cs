using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Application.Commands.Rules;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Classification;

/// <summary>Propose, apply, undo, expiry, limits and conflicts: the contract every write of S9 will use.</summary>
public class ChangeSetTests(PostgresFixture postgres) : ClassificationTestBase(postgres)
{
    private async Task<(Guid Salary, Guid RuleId, Guid[] Tx)> SalaryScenarioAsync(int count = 3)
    {
        var salary = await NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var rule = await SaveRuleAsync("Maria", Contains("maria garcia"), $$"""{"setCategory":"{{salary}}"}""", priority: 10);
        var ids = new List<Guid>();
        for (var i = 0; i < count; i++)
        {
            ids.Add(await H.AddTransactionAsync("TRANSFERENCIA", -900m, $"2026-0{i + 1}-28", counterparty: "MARIA GARCIA"));
        }

        await H.AddTransactionAsync("COMPRA TIENDA", -20m, "2026-03-02");

        return (salary, rule.Id, [.. ids]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task PreviewingARule_ShowsWhatWouldChange_AndWritesNothing()
    {
        var (salary, _, _) = await SalaryScenarioAsync();
        var before = await FingerprintAsync();

        var preview = (await H.AskAsync(m => m.Send(new PreviewRule(null, "Maria", 10, true, J(Contains("maria garcia")), J($$"""{"setCategory":"{{salary}}"}"""), Ui), Ct))).Value!;

        preview.Errors.ShouldBeEmpty();
        (preview.Matched, preview.Changed, preview.LockedMatched, preview.ExceedsLimit).ShouldBe((3, 3, 0, false));
        preview.MatchedTotals.ShouldBe([new CurrencyTotalDto("EUR", 3, -2700m)]);
        preview.Sample.Count.ShouldBe(3);
        preview.Sample.ShouldAllBe(s => s.BeforeCategoryId == null && s.AfterCategoryId == salary && s.AfterCategory == "Housekeeping/Salary");
        preview.Diff!.Categories.Single(c => c.CategoryId == salary).AfterTotal.ShouldBe(-2700m);
        (await FingerprintAsync()).ShouldBe(before);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task PreviewingAnInvalidRule_ReportsTheErrors_AndStillWritesNothing()
    {
        var before = await FingerprintAsync();

        var preview = (await H.AskAsync(m => m.Send(new PreviewRule(null, "x", 10, true, J("""{"all":[{"field":"nope","op":"contains","value":"x"}]}"""), J("""{"setCategoryPath":"Does/Not/Exist"}"""), Ui), Ct))).Value!;

        preview.Errors.ShouldContain(e => e.Location == "/actions/setCategoryPath" && e.Code == "path-not-found");
        preview.Diff.ShouldBeNull();
        (await FingerprintAsync()).ShouldBe(before);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ProposingADraft_WritesNoMovement_ButStoresTheItemsAndTheDiff()
    {
        var (salary, ruleId, tx) = await SalaryScenarioAsync();
        var movementsBefore = await H.QueryAsync(db => db.Transactions.AsNoTracking().OrderBy(t => t.Id).Select(t => new { t.Id, t.CategoryId, t.UpdatedAt }).ToListAsync(Ct));

        var draft = await ProposeAsync(ruleId);

        (draft.Status, draft.Kind, draft.Origin, draft.ItemCount, draft.RuleId).ShouldBe(("Draft", "RuleApply", "Ui", 3, ruleId));
        draft.ExpiresAt.ShouldBe(H.Clock.Now.AddMinutes(15));
        draft.Summary.GetProperty("categories").EnumerateArray().Any(c => c.GetProperty("categoryId").ValueKind == System.Text.Json.JsonValueKind.String && c.GetProperty("categoryId").GetGuid() == salary).ShouldBeTrue();
        (await H.QueryAsync(db => db.ChangeSetItems.CountAsync(i => i.ChangeSetId == draft.Id, Ct))).ShouldBe(3);
        (await H.QueryAsync(db => db.Transactions.AsNoTracking().OrderBy(t => t.Id).Select(t => new { t.Id, t.CategoryId, t.UpdatedAt }).ToListAsync(Ct))).ShouldBe(movementsBefore);
        tx.Length.ShouldBe(3);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Applying_ClassifiesTheMovements_WithTheirRuleAndChangeSet_AndIsIdempotent()
    {
        var (salary, ruleId, tx) = await SalaryScenarioAsync();
        var draft = await ProposeAsync(ruleId);

        var applied = await ApplyAsync(draft.Id);
        var again = await ApplyAsync(draft.Id);

        applied.Status.ShouldBe("Applied");
        again.Status.ShouldBe("Applied");
        foreach (var id in tx)
        {
            var row = await H.TransactionAsync(id);
            (row.CategoryId, row.ClassificationSource, row.RuleId, row.ChangeSetId, row.MovementType).ShouldBe((salary, ClassificationSource.Rule, ruleId, draft.Id, MovementType.Expense));
        }

        (await H.QueryAsync(db => db.AuditLog.CountAsync(a => a.Action == "classification.change-set.applied", Ct))).ShouldBe(1);
        (await H.QueryAsync(db => db.ChangeSetItems.CountAsync(i => i.ChangeSetId == draft.Id && i.Outcome == ItemOutcome.Applied, Ct))).ShouldBe(3);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Undoing_RestoresEveryMovement_AndIsIdempotent()
    {
        var (_, ruleId, tx) = await SalaryScenarioAsync();
        var applied = await ApplyAsync((await ProposeAsync(ruleId)).Id);

        var undone = await UndoAsync(applied.Id);
        var again = await UndoAsync(applied.Id);

        (undone.Status, again.Status, undone.SkippedCount).ShouldBe(("Undone", "Undone", 0));
        foreach (var id in tx)
        {
            var row = await H.TransactionAsync(id);
            (row.CategoryId, row.ClassificationSource, row.RuleId, row.ChangeSetId).ShouldBe((null, null, null, null));
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Undoing_SkipsAndReports_AMovementSomeoneChangedAfterTheApply()
    {
        var (salary, ruleId, tx) = await SalaryScenarioAsync();
        var applied = await ApplyAsync((await ProposeAsync(ruleId)).Id);
        var housing = await CategoryIdAsync("housing");
        (await ClassifyAsync(tx[1], category: housing)).IsSuccess.ShouldBeTrue();

        var undone = await UndoAsync(applied.Id);

        undone.Skipped.ShouldBe([new SkippedItemDto(tx[1], "changed-since-apply")]);
        (await H.TransactionAsync(tx[0])).CategoryId.ShouldBeNull();
        (await H.TransactionAsync(tx[2])).CategoryId.ShouldBeNull();
        var kept = await H.TransactionAsync(tx[1]);
        kept.CategoryId.ShouldBe(housing);
        kept.ClassificationSource.ShouldBe(ClassificationSource.Manual);
        salary.ShouldNotBe(Guid.Empty);
        var skipped = (await H.AskAsync(m => m.Send(new GetChangeSetItems(applied.Id, 1, 50, "UndoSkipped"), Ct))).Value!;
        skipped.Items.Select(i => i.TransactionId).ShouldBe([tx[1]]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Applying_SkipsAndReports_AMovementChangedSinceTheDraft_AndLeavesItAlone()
    {
        var (_, ruleId, tx) = await SalaryScenarioAsync();
        var draft = await ProposeAsync(ruleId);
        var housing = await CategoryIdAsync("housing");
        await ClassifyAsync(tx[0], category: housing);

        var applied = await ApplyAsync(draft.Id);

        applied.Skipped.ShouldBe([new SkippedItemDto(tx[0], "changed-since-draft")]);
        (await H.TransactionAsync(tx[0])).CategoryId.ShouldBe(housing);
        (await H.TransactionAsync(tx[1])).ClassificationSource.ShouldBe(ClassificationSource.Rule);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ADraft_ExpiresAfterFifteenMinutes_AndCanNoLongerBeApplied()
    {
        var (_, ruleId, tx) = await SalaryScenarioAsync();
        var draft = await ProposeAsync(ruleId);

        H.Clock.Now = H.Clock.Now.AddMinutes(14);
        (await H.AskAsync(m => m.Send(new GetChangeSet(draft.Id), Ct))).Value!.Status.ShouldBe("Draft");

        H.Clock.Now = H.Clock.Now.AddMinutes(2);
        var result = await H.AskAsync(m => m.Send(new ApplyChangeSet(draft.Id, Ui), Ct));

        (result.Kind, result.Code).ShouldBe((ErrorKind.Conflict, "change-set-expired"));
        (await H.AskAsync(m => m.Send(new GetChangeSet(draft.Id), Ct))).Value!.Status.ShouldBe("Expired");
        (await H.TransactionAsync(tx[0])).CategoryId.ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AChangeLargerThanTheLimit_IsRefused_NothingIsStored()
    {
        var (_, ruleId, _) = await SalaryScenarioAsync(count: 4);
        H.Settings.MaxUi = 3;
        var before = await FingerprintAsync();

        var result = await H.AskAsync(m => m.Send(new ProposeRuleApply(ruleId, Ui), Ct));
        var housing = await CategoryIdAsync("housing");
        var preview = (await H.AskAsync(m => m.Send(new PreviewRule(ruleId, "Maria", 10, true, J(Contains("maria garcia")), J($$"""{"setCategory":"{{housing}}"}"""), Ui), Ct))).Value!;

        (result.Kind, result.Code).ShouldBe((ErrorKind.Invalid, "change-set-too-large"));
        preview.ExceedsLimit.ShouldBeTrue();
        (await FingerprintAsync()).ShouldBe(before);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheLimitDependsOnWhoProposes_TheMcpHasTheTighterOne()
    {
        var (_, ruleId, _) = await SalaryScenarioAsync();
        H.Settings.MaxMcp = 2;

        var result = await H.AskAsync(m => m.Send(new ProposeRuleApply(ruleId, ChangeOrigin.Mcp), Ct));
        var ui = await H.AskAsync(m => m.Send(new ProposeRuleApply(ruleId, ChangeOrigin.Ui), Ct));

        result.Code.ShouldBe("change-set-too-large");
        ui.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ProposingWhenNothingWouldChange_StoresNothing()
    {
        var rule = await SaveRuleAsync("None", Contains("zzz-never"), $$"""{"setCategory":"{{await CategoryIdAsync("housing")}}"}""");
        var before = await FingerprintAsync();

        var result = await H.AskAsync(m => m.Send(new ProposeRuleApply(rule.Id, Ui), Ct));

        result.Code.ShouldBe("nothing-to-change");
        (await FingerprintAsync()).ShouldBe(before);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TwoAppliesAtOnce_ApplyTheChangeOnce_AndBothAnswerApplied()
    {
        var (_, ruleId, tx) = await SalaryScenarioAsync(count: 3);
        var draft = await ProposeAsync(ruleId);

        var results = await Task.WhenAll(
            Task.Run(() => H.AskAsync(m => m.Send(new ApplyChangeSet(draft.Id, Ui), Ct)), Ct),
            Task.Run(() => H.AskAsync(m => m.Send(new ApplyChangeSet(draft.Id, Ui), Ct)), Ct));

        results.ShouldAllBe(r => r.IsSuccess && r.Value!.Status == "Applied");
        (await H.QueryAsync(db => db.AuditLog.CountAsync(a => a.Action == "classification.change-set.applied", Ct))).ShouldBe(1);
        (await H.QueryAsync(db => db.ChangeSetItems.CountAsync(i => i.ChangeSetId == draft.Id && i.Outcome == ItemOutcome.Applied, Ct))).ShouldBe(3);
        foreach (var id in tx)
        {
            (await H.TransactionAsync(id)).ChangeSetId.ShouldBe(draft.Id);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ASingleManualChange_IsAppliedAtOnce_Recorded_AndCanBeUndone()
    {
        var (_, _, tx) = await SalaryScenarioAsync();
        var housing = await CategoryIdAsync("housing");

        var set = (await ClassifyAsync(tx[0], category: housing)).Value!;

        (set.Status, set.Kind, set.ItemCount, set.ExpiresAt).ShouldBe(("Applied", "Manual", 1, null));
        var row = await H.TransactionAsync(tx[0]);
        (row.CategoryId, row.ClassificationSource, row.ManualLocked, row.ChangeSetId).ShouldBe((housing, ClassificationSource.Manual, true, set.Id));

        (await UndoAsync(set.Id)).Status.ShouldBe("Undone");
        var restored = await H.TransactionAsync(tx[0]);
        (restored.CategoryId, restored.ManualLocked, restored.ClassificationSource).ShouldBe((null, false, null));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ADraftCannotBeUndone_AnUndoneSetCannotBeAppliedAgain_AndUnknownSetsAreNotFound()
    {
        var (_, ruleId, _) = await SalaryScenarioAsync();
        var draft = await ProposeAsync(ruleId);

        (await H.AskAsync(m => m.Send(new UndoChangeSet(draft.Id, Ui), Ct))).Code.ShouldBe("change-set-not-applied");
        await ApplyAsync(draft.Id);
        await UndoAsync(draft.Id);

        (await H.AskAsync(m => m.Send(new ApplyChangeSet(draft.Id, Ui), Ct))).Code.ShouldBe("change-set-not-applicable");
        (await H.AskAsync(m => m.Send(new ApplyChangeSet(Guid.NewGuid(), Ui), Ct))).Code.ShouldBe("change-set-not-found");
        (await H.AskAsync(m => m.Send(new UndoChangeSet(Guid.NewGuid(), Ui), Ct))).Code.ShouldBe("change-set-not-found");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheHistory_ListsChangeSetsNewestFirst_AndTheirItemsPageByPage()
    {
        var (_, ruleId, tx) = await SalaryScenarioAsync(count: 3);
        var first = await ApplyAsync((await ProposeAsync(ruleId)).Id);
        H.Clock.Now = H.Clock.Now.AddMinutes(1);
        var second = await ClassifyAsync(tx[0], category: await CategoryIdAsync("housing"));

        var page = (await H.AskAsync(m => m.Send(new ListChangeSets(1, 10), Ct))).Value!;
        var items = (await H.AskAsync(m => m.Send(new GetChangeSetItems(first.Id, 1, 2, null), Ct))).Value!;

        page.Total.ShouldBe(2);
        page.Items.Select(i => i.Id).ShouldBe([second.Value!.Id, first.Id], ignoreOrder: true);
        (items.Total, items.Items.Count).ShouldBe((3, 2));
        items.Items.ShouldAllBe(i => i.AfterCategory == "Housekeeping/Salary" && i.BeforeCategory == null);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EveryStepIsAudited_WithIdsCountsAndTheOrigin_NeverNamesOrAmounts()
    {
        var (_, ruleId, _) = await SalaryScenarioAsync();
        var set = await ApplyAsync((await ProposeAsync(ruleId)).Id);
        await UndoAsync(set.Id);

        var rows = await H.QueryAsync(db => db.AuditLog.AsNoTracking().Where(a => a.Action.StartsWith("classification.")).Select(a => new { a.Action, a.Details }).ToListAsync(Ct));
        var text = string.Join(" | ", rows.Select(r => $"{r.Action} {r.Details}"));

        text.ShouldContain("classification.change-set.proposed");
        text.ShouldContain("classification.change-set.applied");
        text.ShouldContain("classification.change-set.undone");
        text.ShouldContain("classification.rule.created");
        text.ShouldContain("\"origin\": \"Ui\"");
        // The ids are random GUIDs and may contain "900" by chance: only what is not an id can leak an amount.
        var withoutIds = Regex.Replace(text, "[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}", "");
        withoutIds.ShouldNotContain("MARIA", Case.Insensitive);
        withoutIds.ShouldNotContain("900");
    }
}

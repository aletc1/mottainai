using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Application.Commands.Trees;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Classification;

/// <summary>Merging a node into another: movements, tags, children and rules move; the source is archived; the set is recorded and cannot be undone as a whole.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class MergeTests(PostgresFixture postgres) : ClassificationTestBase(postgres)
{
    private Task<Result<MergeResultDto>> MergeAsync(TreeKind kind, Guid source, Guid target) => H.AskAsync(m => m.Send(new MergeNodes(kind, source, target, Ui), Ct));

    [Fact]
    [Trait("Category", "Integration")]
    public async Task MergingACategory_MovesItsMovementsChildrenAndRules_AndArchivesTheSource()
    {
        var source = await NodeAsync(TreeKind.Category, "Old taxes");
        var child = await NodeAsync(TreeKind.Category, "Old taxes/Social");
        var target = await NodeAsync(TreeKind.Category, "Taxes 2");
        var rule = await SaveRuleAsync("old", Contains("tgss"), $$"""{"setCategory":"{{source}}"}""");
        var inSource = await H.AddTransactionAsync("TGSS", -250m);
        var inChild = await H.AddTransactionAsync("Other", -10m);
        var untouched = await H.AddTransactionAsync("Cine", -12m);
        await ClassifyAsync(inSource, category: source);
        await ClassifyAsync(inChild, category: child);

        var result = (await MergeAsync(TreeKind.Category, source, target)).Value!;

        (result.Movements, result.Children, result.Rules).ShouldBe((1, 1, 1));
        (await H.TransactionAsync(inSource)).CategoryId.ShouldBe(target);
        (await H.TransactionAsync(inChild)).CategoryId.ShouldBe(child); // its category node moved, the movement stays on it
        (await H.TransactionAsync(untouched)).CategoryId.ShouldBeNull();
        var tree = (await H.AskAsync(m => m.Send(new GetTree(TreeKind.Category, true), Ct))).Value!;
        tree.Single(n => n.Id == source).IsActive.ShouldBeFalse();
        tree.Single(n => n.Id == child).Path.ShouldBe("Taxes 2/Social");
        var stored = (await H.AskAsync(m => m.Send(new Web.Application.Commands.Rules.GetRule(rule.Id), Ct))).Value!;
        stored.Rule.Actions.GetProperty("setCategory").GetGuid().ShouldBe(target);
        stored.Versions.Count.ShouldBe(2);
        (await H.QueryAsync(db => db.ChangeSets.AsNoTracking().SingleAsync(c => c.Id == result.ChangeSetId, Ct))).Kind.ShouldBe(ChangeSetKind.Merge);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AMergeCannotBeUndoneAsAWhole()
    {
        var source = await NodeAsync(TreeKind.Category, "A");
        var target = await NodeAsync(TreeKind.Category, "B");
        var id = await H.AddTransactionAsync("x", -1m);
        await ClassifyAsync(id, category: source);
        var merged = (await MergeAsync(TreeKind.Category, source, target)).Value!;

        var undo = await H.AskAsync(m => m.Send(new UndoChangeSet(merged.ChangeSetId!.Value, Ui), Ct));

        undo.Code.ShouldBe("change-set-not-undoable");
        (await H.TransactionAsync(id)).CategoryId.ShouldBe(target);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task MergingAnEmptyNode_StillMovesTheChildrenAndArchives_WithNoChangeSet()
    {
        var source = await NodeAsync(TreeKind.Category, "Empty/Kid");
        var empty = await NodeAsync(TreeKind.Category, "Empty");
        var target = await NodeAsync(TreeKind.Category, "Target");

        var result = (await MergeAsync(TreeKind.Category, empty, target)).Value!;

        (result.ChangeSetId, result.Movements, result.Children).ShouldBe((null, 0, 1));
        (await H.AskAsync(m => m.Send(new GetTree(TreeKind.Category, false), Ct))).Value!.Single(n => n.Id == source).Path.ShouldBe("Target/Kid");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task MergeRefusals_SameNodeProtectedCycleNameClashAndMissing()
    {
        var a = await NodeAsync(TreeKind.Category, "A/Same");
        var aRoot = await NodeAsync(TreeKind.Category, "A");
        var b = await NodeAsync(TreeKind.Category, "B/Same");
        var bRoot = await NodeAsync(TreeKind.Category, "B");
        var transfers = await CategoryIdAsync("internal_transfer");

        (await MergeAsync(TreeKind.Category, aRoot, aRoot)).Code.ShouldBe("same-node");
        (await MergeAsync(TreeKind.Category, transfers, bRoot)).Code.ShouldBe("node-protected");
        (await MergeAsync(TreeKind.Category, aRoot, a)).Code.ShouldBe("cycle");
        (await MergeAsync(TreeKind.Category, aRoot, bRoot)).Code.ShouldBe("duplicate-name");
        (await MergeAsync(TreeKind.Category, aRoot, Guid.NewGuid())).Code.ShouldBe("node-not-found");
        b.ShouldNotBe(a);
        (await H.AskAsync(m => m.Send(new GetTree(TreeKind.Category, false), Ct))).Value!.Single(n => n.Id == aRoot).IsActive.ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task MergingATag_MovesItsTags_WithoutDuplicates_AndRepointsTheRules()
    {
        var source = await NodeAsync(TreeKind.Tag, "Old");
        var target = await NodeAsync(TreeKind.Tag, "New");
        var rule = await SaveRuleAsync("tags", Contains("tgss"), $$"""{"addTags":["{{source}}"]}""");
        var only = await H.AddTransactionAsync("TGSS 1", -1m);
        var both = await H.AddTransactionAsync("TGSS 2", -1m);
        await ClassifyAsync(only, addTags: [source]);
        await ClassifyAsync(both, addTags: [source, target]);

        var result = (await MergeAsync(TreeKind.Tag, source, target)).Value!;

        (result.Movements, result.Rules).ShouldBe((2, 1));
        (await H.TagsOfAsync(only)).Select(t => t.TagId).ShouldBe([target]);
        (await H.TagsOfAsync(both)).Select(t => t.TagId).ShouldBe([target]);
        (await H.AskAsync(m => m.Send(new Web.Application.Commands.Rules.GetRule(rule.Id), Ct))).Value!.Rule.Actions.GetProperty("addTags")[0].GetGuid().ShouldBe(target);
    }

    private async Task<Guid> ChildOfAsync(string parentKey, string name)
    {
        var parent = await CategoryIdAsync(parentKey);
        var created = await H.AskAsync(m => m.Send(new CreateNode(TreeKind.Category, parent, name, null, null, null, null, Ui), Ct));
        created.IsSuccess.ShouldBeTrue(created.Code);

        return created.Value!.Id;
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task MergingATransferCategoryIntoAnExpenseOne_GivesItsMovementsTheTypeOfTheirNewCategory()
    {
        var cardPayments = await ChildOfAsync("internal_transfer", "Pagos de tarjeta");
        var groceries = await CategoryIdAsync("groceries");
        var viaRule = await H.AddTransactionAsync("liquidacion", -300m);
        var byHand = await H.AddTransactionAsync("otro", -20m);
        await ClassifyAsync(viaRule, category: cardPayments);
        await ClassifyAsync(byHand, category: cardPayments, type: MovementType.Saving); // a type somebody chose is not the one the category implied
        (await H.TransactionAsync(viaRule)).MovementType.ShouldBe(MovementType.InternalTransfer);

        (await MergeAsync(TreeKind.Category, cardPayments, groceries)).IsSuccess.ShouldBeTrue();

        (await H.TransactionAsync(viaRule)).MovementType.ShouldBe(MovementType.Expense);
        (await H.TransactionAsync(byHand)).MovementType.ShouldBe(MovementType.Saving);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AMoveThatChangesTheKindOfACategoryWithMovements_IsRefused_ButAnEmptyOneMoves()
    {
        var extras = await NodeAsync(TreeKind.Category, "Extras");
        var empty = await NodeAsync(TreeKind.Category, "Vacia");
        var transfers = await CategoryIdAsync("internal_transfer");
        await ClassifyAsync(await H.AddTransactionAsync("x", -5m), category: extras);

        (await H.AskAsync(m => m.Send(new MoveNode(TreeKind.Category, extras, transfers, Ui), Ct))).Code.ShouldBe("kind-change-has-movements");
        (await H.AskAsync(m => m.Send(new MoveNode(TreeKind.Category, empty, transfers, Ui), Ct))).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AMergeWhoseMovementChangedAfterThePlan_KeepsNothing_AndLeavesTheSourceActive()
    {
        var source = await NodeAsync(TreeKind.Category, "Origen");
        var target = await NodeAsync(TreeKind.Category, "Destino");
        var id = await H.AddTransactionAsync("x", -5m);
        await ClassifyAsync(id, category: source);
        var plan = await H.WithServiceAsync<Web.Application.Classification.ChangePlanner, Web.Application.Classification.ChangePlan>(p => p.PlanMergeAsync(TreeKind.Category, source, target, Ct));
        // Somebody recategorises the movement between the plan and the apply.
        await ClassifyAsync(id, category: await CategoryIdAsync("groceries"));
        var mutated = false;

        var result = await H.WithServiceAsync<Web.Application.Classification.ChangeSetService, Result<ChangeSetDto>>(s =>
            s.CreateAsync(plan, new Web.Application.Classification.ChangeActor(null, Ui), applyNow: true, Ct, _ =>
            {
                mutated = true;
                return Task.CompletedTask;
            }));

        result.Code.ShouldBe("changed-since-draft");
        mutated.ShouldBeFalse(); // the source was not archived
        (await H.TransactionAsync(id)).CategoryId.ShouldBe(await CategoryIdAsync("groceries"));
        (await H.QueryAsync(db => db.ChangeSets.CountAsync(c => c.Kind == ChangeSetKind.Merge, Ct))).ShouldBe(0);
    }
}

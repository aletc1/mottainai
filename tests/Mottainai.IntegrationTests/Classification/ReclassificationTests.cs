using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Classification;

/// <summary>Bulk changes by a person: by ids or by filter, with a category, a movement type and tags, always through a change set.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class ReclassificationTests(PostgresFixture postgres) : ClassificationTestBase(postgres)
{
    private async Task<ChangeSetDto> ProposeAsync(IReadOnlyList<Guid>? ids, TransactionFilter? filter, ManualChange change)
    {
        var result = await H.AskAsync(m => m.Send(new ProposeReclassification(ids, filter, change, Ui), Ct));
        result.IsSuccess.ShouldBeTrue(result.Code);

        return result.Value!;
    }

    private static ManualChange Set(Guid? category = null, MovementType? type = null, Guid[]? add = null, Guid[]? remove = null, bool reset = false) =>
        new(category, type, add ?? [], remove ?? [], reset);

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ByIds_ADraftShowsTheDiff_AndApplyingLocksTheMovementsAgainstRules()
    {
        var leisure = await CategoryIdAsync("leisure");
        var a = await H.AddTransactionAsync("COMPRA MERCADONA", -40m);
        var b = await H.AddTransactionAsync("Cafe", -3m);
        var other = await H.AddTransactionAsync("Otro", -9m);

        var draft = await ProposeAsync([a, b], null, Set(category: leisure));
        (await H.TransactionAsync(a)).CategoryId.ShouldBeNull();
        var applied = await ApplyAsync(draft.Id);

        (draft.Kind, draft.ItemCount).ShouldBe(("Reclassify", 2));
        applied.Status.ShouldBe("Applied");
        foreach (var id in new[] { a, b })
        {
            var row = await H.TransactionAsync(id);
            (row.CategoryId, row.ClassificationSource, row.ManualLocked).ShouldBe((leisure, ClassificationSource.Manual, true));
        }

        (await H.TransactionAsync(other)).CategoryId.ShouldBeNull();

        // A rule run afterwards leaves the locked movements alone (it only gives the other one the type its sign says).
        var rules = (await H.AskAsync(m => m.Send(new Web.Application.Commands.Rules.ProposeApplyAllRules(Ui), Ct))).Value!;
        rules.ItemCount.ShouldBe(1);
        rules.Summary.GetProperty("sample")[0].GetGuid().ShouldBe(other);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ByFilter_TheMovementsThatMatchAreChanged_IncludingTheDescendantsOfACategory()
    {
        var housing = await CategoryIdAsync("housing");
        var rent = await CategoryIdAsync("housing.rent");
        var leisure = await CategoryIdAsync("leisure");
        var inRoot = await H.AddTransactionAsync("Seguro hogar", -50m, "2026-02-10");
        var inChild = await H.AddTransactionAsync("Alquiler", -800m, "2026-02-11");
        var outside = await H.AddTransactionAsync("Cine", -12m, "2026-02-12");
        await ClassifyAsync(inRoot, category: housing);
        await ClassifyAsync(inChild, category: rent);
        await ClassifyAsync(outside, category: leisure);

        var draft = await ProposeAsync(null, new TransactionFilter(CategoryId: housing), Set(category: await CategoryIdAsync("utilities")));
        await ApplyAsync(draft.Id);

        draft.ItemCount.ShouldBe(2);
        var utilities = await CategoryIdAsync("utilities");
        (await H.TransactionAsync(inRoot)).CategoryId.ShouldBe(utilities);
        (await H.TransactionAsync(inChild)).CategoryId.ShouldBe(utilities);
        (await H.TransactionAsync(outside)).CategoryId.ShouldBe(leisure);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ByFilter_Uncategorised_TextAmountAndDates_SelectTheRightMovements()
    {
        var leisure = await CategoryIdAsync("leisure");
        var match = await H.AddTransactionAsync("Pago Maria", -900m, "2026-02-27");
        await H.AddTransactionAsync("Pago Maria", -900m, "2026-05-27"); // outside the dates
        await H.AddTransactionAsync("Pago Pedro", -900m, "2026-02-27"); // other text
        await H.AddTransactionAsync("Pago Maria", -20m, "2026-02-27"); // outside the amounts
        var done = await H.AddTransactionAsync("Pago Maria", -900m, "2026-02-26");
        await ClassifyAsync(done, category: leisure); // not uncategorised

        var draft = await ProposeAsync(null, new TransactionFilter(Text: "maria", From: new DateOnly(2026, 2, 1), To: new DateOnly(2026, 3, 31), MinAmount: -1000m, MaxAmount: -100m, Uncategorised: true, Sign: "debit"), Set(category: await CategoryIdAsync("housing")));

        draft.ItemCount.ShouldBe(1);
        draft.Summary.GetProperty("sample")[0].GetGuid().ShouldBe(match);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Tags_AreAddedAsThePersonsOwn_AndRemoved_WhateverTheirSource()
    {
        var mine = await NodeAsync(TreeKind.Tag, "Holiday");
        var social = await NodeAsync(TreeKind.Tag, "Taxes/Social security");
        var rule = await SaveRuleAsync("TGSS", Contains("tgss"), $$"""{"addTags":["{{social}}"]}""");
        var id = await H.AddTransactionAsync("TGSS", -250m);
        await ApplyAsync((await base.ProposeAsync(rule.Id)).Id);

        await ApplyAsync((await ProposeAsync([id], null, Set(add: [mine], remove: [social]))).Id);

        (await H.TagsOfAsync(id)).Select(t => (t.TagId, t.Source)).ShouldBe([(mine, TagSource.Manual)]);
        // The movement's category was never touched, and it is not locked: only its tags changed.
        var row = await H.TransactionAsync(id);
        (row.ManualLocked, row.ClassificationSource, row.CategoryId).ShouldBe((false, ClassificationSource.Rule, await CategoryIdAsync("taxes.other_taxes")));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AMovementType_ChosenByHand_IsLocked_AndACategoryOfAnotherKindDerivesIt()
    {
        var transfers = await CategoryIdAsync("internal_transfer");
        var saving = await H.AddTransactionAsync("Traspaso", -500m);
        var byCategory = await H.AddTransactionAsync("Traspaso 2", -300m);

        await ApplyAsync((await ProposeAsync([saving], null, Set(type: MovementType.Saving))).Id);
        await ApplyAsync((await ProposeAsync([byCategory], null, Set(category: transfers))).Id);

        var typed = await H.TransactionAsync(saving);
        (typed.MovementType, typed.ManualLocked, typed.CategoryId).ShouldBe((MovementType.Saving, true, null));
        (await H.TransactionAsync(byCategory)).MovementType.ShouldBe(MovementType.InternalTransfer);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Undoing_ABulkReclassification_PutsEveryMovementBack()
    {
        var leisure = await CategoryIdAsync("leisure");
        var ids = new List<Guid>();
        for (var i = 0; i < 4; i++)
        {
            ids.Add(await H.AddTransactionAsync($"Compra {i}", -10m - i));
        }

        var set = await ApplyAsync((await ProposeAsync(ids, null, Set(category: leisure))).Id);
        await UndoAsync(set.Id);

        foreach (var id in ids)
        {
            var row = await H.TransactionAsync(id);
            (row.CategoryId, row.ManualLocked, row.ClassificationSource, row.ChangeSetId).ShouldBe((null, false, null, null));
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [Trait("Category", "Integration")]
    public async Task ASelectionNeedsExactlyOneOfIdsOrFilter(bool both, bool _)
    {
        var id = await H.AddTransactionAsync("x", -1m);
        var change = Set(category: await CategoryIdAsync("leisure"));

        var result = await H.AskAsync(m => m.Send(new ProposeReclassification(both ? [id] : null, both ? new TransactionFilter() : null, change, Ui), Ct));

        result.Code.ShouldBe("invalid-selection");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ABadChange_IsRefusedBeforeAnythingIsPlanned()
    {
        var id = await H.AddTransactionAsync("x", -1m);
        var archived = await NodeAsync(TreeKind.Category, "Old");
        await H.AskAsync(m => m.Send(new Web.Application.Commands.Trees.ArchiveNode(TreeKind.Category, archived, true, Ui), Ct));
        var before = await FingerprintAsync();
        var leisure = await CategoryIdAsync("leisure");

        async Task<string?> CodeOfAsync(ManualChange change) => (await H.AskAsync(m => m.Send(new ProposeReclassification([id], null, change, Ui), Ct))).Code;

        (await CodeOfAsync(Set())).ShouldBe("invalid-change");
        (await CodeOfAsync(Set(category: leisure, reset: true))).ShouldBe("invalid-change");
        (await CodeOfAsync(Set(type: MovementType.Unknown))).ShouldBe("invalid-change");
        (await CodeOfAsync(Set(add: [leisure], remove: [leisure]))).ShouldBe("invalid-change");
        (await CodeOfAsync(Set(category: archived))).ShouldBe("category-not-found");
        (await CodeOfAsync(Set(category: Guid.NewGuid()))).ShouldBe("category-not-found");
        (await CodeOfAsync(Set(add: [Guid.NewGuid()]))).ShouldBe("tag-not-found");
        (await FingerprintAsync()).ShouldBe(before);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFilterThatNamesAMissingNode_IsRefused()
    {
        var change = Set(category: await CategoryIdAsync("leisure"));

        var result = await H.AskAsync(m => m.Send(new ProposeReclassification(null, new TransactionFilter(CategoryId: Guid.NewGuid()), change, Ui), Ct));

        result.Code.ShouldBe("node-not-found");
    }

    private new async Task<ChangeSetDto> ApplyAsync(Guid id) => await base.ApplyAsync(id);
}

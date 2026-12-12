using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Commands.ChangeSets;
using Mottainai.Web.Application.Commands.Rules;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Classification;

/// <summary>Family B acts with family A's ids through every new handler: nothing is visible, nothing changes.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class ClassificationIsolationTests(PostgresFixture postgres) : ClassificationTestBase(postgres)
{
    private ClassificationHarness _b = null!;

    private async Task<(Guid Salary, Guid Rule, Guid Tx, Guid Set)> FamilyAWorkAsync()
    {
        var salary = await NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var rule = await SaveRuleAsync("Maria", Contains("maria"), $$"""{"setCategory":"{{salary}}"}""");
        var tx = await H.AddTransactionAsync("pago maria", -900m);
        var set = await ApplyAsync((await ProposeAsync(rule.Id)).Id);

        return (salary, rule.Id, tx, set.Id);
    }

    private async Task<T> AsBAsync<T>(Func<DispatchR.IMediator, ValueTask<T>> request)
    {
        _b ??= await ClassificationHarness.CreateAsync(Database, "Family B");

        return await _b.AskAsync(request);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnotherFamily_CannotSee_Apply_Undo_OrReadTheItemsOfAChangeSet()
    {
        var (_, _, _, set) = await FamilyAWorkAsync();

        (await AsBAsync(m => m.Send(new GetChangeSet(set), Ct))).Code.ShouldBe("change-set-not-found");
        (await AsBAsync(m => m.Send(new GetChangeSetItems(set, 1, 10, null), Ct))).Code.ShouldBe("change-set-not-found");
        (await AsBAsync(m => m.Send(new ApplyChangeSet(set, Ui), Ct))).Code.ShouldBe("change-set-not-found");
        (await AsBAsync(m => m.Send(new UndoChangeSet(set, Ui), Ct))).Code.ShouldBe("change-set-not-found");
        (await AsBAsync(m => m.Send(new ListChangeSets(1, 50), Ct))).Value!.Total.ShouldBe(0);
        (await H.AskAsync(m => m.Send(new GetChangeSet(set), Ct))).Value!.Status.ShouldBe("Applied");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnotherFamily_CannotSeeOrUseTheRulesOfThisOne()
    {
        var (_, rule, _, _) = await FamilyAWorkAsync();

        (await AsBAsync(m => m.Send(new GetRule(rule), Ct))).Code.ShouldBe("rule-not-found");
        (await AsBAsync(m => m.Send(new ProposeRuleApply(rule, Ui), Ct))).Code.ShouldBe("rule-not-found");
        (await AsBAsync(m => m.Send(new SetRuleEnabled(rule, false, Ui), Ct))).Code.ShouldBe("rule-not-found");
        (await AsBAsync(m => m.Send(new PreviewRule(rule, "x", 1, true, J(Contains("a")), J("""{"setMovementType":"Saving"}"""), Ui), Ct))).Code.ShouldBe("rule-not-found");
        (await AsBAsync(m => m.Send(new SaveRule(rule, "x", 1, true, J(Contains("a")), J("""{"setMovementType":"Saving"}"""), Ui), Ct))).Code.ShouldBe("rule-not-found");
        (await AsBAsync(m => m.Send(new ListRules(), Ct))).Value!.ShouldAllBe(r => r.IsSystem); // only B's own seed rules
        (await H.AskAsync(m => m.Send(new GetRule(rule), Ct))).Value!.Versions.Count.ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnotherFamily_CannotClassifyOrReclassifyMovementsOfThisOne()
    {
        var (salary, _, tx, _) = await FamilyAWorkAsync();
        var before = await FingerprintAsync();
        _b = await ClassificationHarness.CreateAsync(Database, "Family B");
        var bLeisure = await _b.CategoryIdAsync("leisure");

        var classify = await AsBAsync(m => m.Send(new ClassifyTransaction(tx, new ManualChange(bLeisure, null, [], [], false), Ui), Ct));
        var reclassify = await AsBAsync(m => m.Send(new ProposeReclassification([tx], null, new ManualChange(bLeisure, null, [], [], false), Ui), Ct));
        var draft = await AsBAsync(m => m.Send(new DraftRuleFromTransaction(tx), Ct));

        classify.Code.ShouldBe("transaction-not-found");
        reclassify.Code.ShouldBe("nothing-to-change");
        draft.Code.ShouldBe("transaction-not-found");
        (await FingerprintAsync()).ShouldBe(before);
        (await H.TransactionAsync(tx)).CategoryId.ShouldBe(salary);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnotherFamilysNodes_CannotBeUsedInAChangeOrARule()
    {
        var (salary, _, _, _) = await FamilyAWorkAsync();
        var social = await NodeAsync(TreeKind.Tag, "Taxes/Social");
        var bTx = await (_b = await ClassificationHarness.CreateAsync(Database, "Family B")).AddTransactionAsync("x", -1m);

        (await AsBAsync(m => m.Send(new ClassifyTransaction(bTx, new ManualChange(salary, null, [], [], false), Ui), Ct))).Code.ShouldBe("category-not-found");
        (await AsBAsync(m => m.Send(new ClassifyTransaction(bTx, new ManualChange(null, null, [social], [], false), Ui), Ct))).Code.ShouldBe("tag-not-found");
        (await AsBAsync(m => m.Send(new SaveRule(null, "x", 1, true, J(Contains("a")), J($$"""{"setCategory":"{{salary}}"}"""), Ui), Ct))).Code.ShouldBe("invalid-rule");
        (await AsBAsync(m => m.Send(new SaveRule(null, "x", 1, true, J(Contains("a")), J($$"""{"addTags":["{{social}}"]}"""), Ui), Ct))).Code.ShouldBe("invalid-rule");
        var bLeisure = await _b.CategoryIdAsync("leisure");
        (await AsBAsync(m => m.Send(new ProposeReclassification(null, new TransactionFilter(CategoryId: salary), new ManualChange(bLeisure, null, [], [], false), Ui), Ct))).Code.ShouldBe("node-not-found");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARuleCannotBeBuiltFromAnotherFamilysMovementIban()
    {
        _b = await ClassificationHarness.CreateAsync(Database, "Family B");
        var aTx = await H.AddTransactionAsync("pago", -1m, iban: H.Hasher.Hash("ES7921000813610123456789"));
        var leisure = await _b.CategoryIdAsync("leisure");

        var preview = (await AsBAsync(m => m.Send(new PreviewRule(null, "x", 1, true, J($$$"""{"all":[{"field":"counterpartyIban","op":"equals","value":{"fromTransaction":"{{{aTx}}}"}}]}"""), J($$"""{"setCategory":"{{leisure}}"}"""), Ui), Ct))).Value!;

        preview.Errors.ShouldContain(e => e.Code == "transaction-not-found");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ApplyingAllRulesInOneFamily_NeverTouchesTheOther()
    {
        _b = await ClassificationHarness.CreateAsync(Database, "Family B");
        var bTx = await _b.AddTransactionAsync("COMPRA MERCADONA", -40m);
        var aTx = await H.AddTransactionAsync("COMPRA MERCADONA", -40m);

        await ApplyAsync((await H.AskAsync(m => m.Send(new ProposeApplyAllRules(Ui), Ct))).Value!.Id);

        (await H.TransactionAsync(aTx)).CategoryId.ShouldNotBeNull();
        (await _b.TransactionAsync(bTx)).CategoryId.ShouldBeNull();
        (await Database.ScalarAsync<long>($"SELECT count(*) FROM change_sets WHERE tenant_id = '{_b.TenantId}'")).ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheHookOfOneFamily_ClassifiesOnlyItsOwnAccount()
    {
        _b = await ClassificationHarness.CreateAsync(Database, "Family B");
        var bTx = await _b.AddTransactionAsync("COMPRA MERCADONA", -40m);
        var aTx = await H.AddTransactionAsync("COMPRA MERCADONA", -40m);

        // Family A's hook is handed family B's id by mistake: the tenant filter finds nothing.
        await H.RunPostSyncAsync(null, bTx, aTx);

        (await H.TransactionAsync(aTx)).CategoryId.ShouldNotBeNull();
        (await _b.TransactionAsync(bTx)).CategoryId.ShouldBeNull();
        (await H.QueryAsync(db => db.ChangeSetItems.AsNoTracking().CountAsync(i => i.TransactionId == bTx, Ct))).ShouldBe(0);
    }
}

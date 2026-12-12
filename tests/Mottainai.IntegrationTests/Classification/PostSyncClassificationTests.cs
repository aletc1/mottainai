using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Classification;

/// <summary>The rules engine in the post-sync hook of S7: only what nobody classified, one System change set per run, nothing twice.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class PostSyncClassificationTests(PostgresFixture postgres) : ClassificationTestBase(postgres)
{
    private Task RunHookAsync(Guid? runId, params Guid[] ids) => H.RunPostSyncAsync(runId, ids);

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheHook_ClassifiesNewMovements_AndRecordsOneSystemChangeSetForTheRun()
    {
        var run = await H.AddSyncRunAsync();
        var supermarket = await H.AddTransactionAsync("COMPRA MERCADONA", -40m);
        var tgss = await H.AddTransactionAsync("TGSS cotizacion", -250m);
        var plain = await H.AddTransactionAsync("Cafe Central", -3m);

        await RunHookAsync(run, supermarket, tgss, plain);

        var groceries = await CategoryIdAsync("groceries.supermarket");
        var row = await H.TransactionAsync(supermarket);
        (row.CategoryId, row.ClassificationSource, row.MovementType).ShouldBe((groceries, ClassificationSource.Rule, MovementType.Expense));
        (await H.TransactionAsync(tgss)).CategoryId.ShouldBe(await CategoryIdAsync("taxes.other_taxes"));
        (await H.TransactionAsync(plain)).CategoryId.ShouldBeNull();

        var sets = await H.QueryAsync(db => db.ChangeSets.AsNoTracking().ToListAsync(Ct));
        var set = sets.ShouldHaveSingleItem();
        (set.Kind, set.Origin, set.Status, set.SyncRunId, set.ItemCount, set.AuthorUserId).ShouldBe((ChangeSetKind.PostSync, ChangeOrigin.System, ChangeSetStatus.Applied, run, 2, null));
        row.ChangeSetId.ShouldBe(set.Id);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheHook_IsIdempotent_TheSameIdsAgainRecordNothing()
    {
        var run = await H.AddSyncRunAsync();
        var id = await H.AddTransactionAsync("COMPRA MERCADONA", -40m);

        await RunHookAsync(run, id);
        var after = await FingerprintAsync();
        await RunHookAsync(run, id);

        (await FingerprintAsync()).ShouldBe(after);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheHook_NeverTouchesAPersonsChoice_NorWhatARuleAlreadyDecided()
    {
        var leisure = await CategoryIdAsync("leisure");
        var manual = await H.AddTransactionAsync("COMPRA MERCADONA", -40m);
        await ClassifyAsync(manual, category: leisure);
        var decided = await H.AddTransactionAsync("COMPRA MERCADONA", -40m);
        var salary = await NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var rule = await SaveRuleAsync("Mercadona is salary", Contains("mercadona"), $$"""{"setCategory":"{{salary}}"}""", priority: 1);
        await ApplyAsync((await ProposeAsync(rule.Id)).Id); // both are now classified (the manual one by the person, the other by the rule)
        await H.AskAsync(m => m.Send(new Web.Application.Commands.Rules.SetRuleEnabled(rule.Id, false, Ui), Ct));
        var before = await FingerprintAsync();

        await RunHookAsync(null, manual, decided);

        (await FingerprintAsync()).ShouldBe(before);
        (await H.TransactionAsync(manual)).CategoryId.ShouldBe(leisure);
        (await H.TransactionAsync(decided)).CategoryId.ShouldBe(salary);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheHook_LetsARuleUpgradeAMovementThatOnlyTheMccMapClassified()
    {
        var byMcc = await H.AddTransactionAsync("TIENDA", -15m, mcc: "5411");
        await RunHookAsync(null, byMcc);
        (await H.TransactionAsync(byMcc)).ClassificationSource.ShouldBe(ClassificationSource.Mcc);
        var salary = await NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        await SaveRuleAsync("Tienda", Contains("tienda"), $$"""{"setCategory":"{{salary}}"}""", priority: 5);

        await RunHookAsync(null, byMcc);

        var row = await H.TransactionAsync(byMcc);
        (row.CategoryId, row.ClassificationSource).ShouldBe((salary, ClassificationSource.Rule));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheHook_WithNoIds_DoesNothing()
    {
        var before = await FingerprintAsync();

        await RunHookAsync(null);

        (await FingerprintAsync()).ShouldBe(before);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ASystemChangeSet_HasNoSizeLimit_AndCanBeUndone()
    {
        H.Settings.MaxUi = 1;
        var run = await H.AddSyncRunAsync();
        var ids = new List<Guid>();
        for (var i = 0; i < 5; i++)
        {
            ids.Add(await H.AddTransactionAsync("COMPRA MERCADONA", -10m - i));
        }

        await RunHookAsync(run, [.. ids]);

        var set = (await H.QueryAsync(db => db.ChangeSets.AsNoTracking().SingleAsync(Ct)));
        set.ItemCount.ShouldBe(5);
        var undone = await UndoAsync(set.Id);
        undone.Status.ShouldBe("Undone");
        (await H.TransactionAsync(ids[0])).CategoryId.ShouldBeNull();
    }
}

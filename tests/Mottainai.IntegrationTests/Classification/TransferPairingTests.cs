using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Classification;

/// <summary>
/// The two legs of a transfer between the family's accounts, found without the counterparty IBAN (the bank does not send it): "Run all rules" proposes them over the history, and the post-sync
/// hook pairs a new movement with the leg an earlier sync of another account already imported.
/// </summary>
[Collection(PostgresCollectionDefinition.Name)]
public class TransferPairingTests(PostgresFixture postgres) : ClassificationTestBase(postgres)
{
    private async Task AssertTransferAsync(Guid id, Guid transferCategory)
    {
        var row = await H.TransactionAsync(id);
        (row.CategoryId, row.MovementType, row.ClassificationSource, row.ManualLocked).ShouldBe((transferCategory, MovementType.InternalTransfer, ClassificationSource.System, false));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task RunAllRules_ProposesBothLegsOfATransfer_AndLeavesTheRestAlone()
    {
        var transfers = await CategoryIdAsync("internal_transfer");
        var second = await H.AddAccountAsync();
        var debit = await H.AddTransactionAsync("TRASPASO", -2000m, "2026-03-10");
        var credit = await H.AddTransactionAsync("ALEJANDRO TAMAYO CASTILLO", 2000m, "2026-03-11", account: second);
        var purchase = await H.AddTransactionAsync("Cafe", -3m, "2026-03-10");
        var salary = await H.AddTransactionAsync("Empresa", 2000m, "2026-04-20", account: second);

        var draft = (await H.AskAsync(m => m.Send(new Web.Application.Commands.Rules.ProposeApplyAllRules(Ui), Ct))).Value!;
        (await H.TransactionAsync(credit)).CategoryId.ShouldBeNull(); // a draft changes nothing
        await ApplyAsync(draft.Id);

        await AssertTransferAsync(debit, transfers);
        await AssertTransferAsync(credit, transfers);
        (await H.TransactionAsync(purchase)).MovementType.ShouldBe(MovementType.Expense);
        (await H.TransactionAsync(salary)).MovementType.ShouldBe(MovementType.Income);
        (await H.TransactionAsync(salary)).CategoryId.ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARepeatedRun_ChangesNothing_AndALaterRuleStillWinsOverThePair()
    {
        var transfers = await CategoryIdAsync("internal_transfer");
        var second = await H.AddAccountAsync();
        var debit = await H.AddTransactionAsync("TRASPASO", -500m, "2026-03-10");
        var credit = await H.AddTransactionAsync("TRASPASO", 500m, "2026-03-10", account: second);
        await ApplyAsync((await H.AskAsync(m => m.Send(new Web.Application.Commands.Rules.ProposeApplyAllRules(Ui), Ct))).Value!.Id);

        (await H.AskAsync(m => m.Send(new Web.Application.Commands.Rules.ProposeApplyAllRules(Ui), Ct))).Code.ShouldBe("nothing-to-change");

        // The pair came from the system: a rule the family writes afterwards decides, as it does over any system classification.
        var leisure = await CategoryIdAsync("leisure");
        var rule = await SaveRuleAsync("Ocio", Contains("TRASPASO"), $$"""{"setCategory":"{{leisure}}"}""");
        await ApplyAsync((await ProposeAsync(rule.Id)).Id);
        (await H.TransactionAsync(debit)).CategoryId.ShouldBe(leisure);
        (await H.TransactionAsync(credit)).CategoryId.ShouldBe(leisure);
        transfers.ShouldNotBe(leisure);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APersonsChoice_IsNeverRevisited_AndItsPartnerIsLeftAlone()
    {
        var leisure = await CategoryIdAsync("leisure");
        var second = await H.AddAccountAsync();
        var debit = await H.AddTransactionAsync("TRASPASO", -700m, "2026-03-10");
        var credit = await H.AddTransactionAsync("TRASPASO", 700m, "2026-03-10", account: second);
        await ClassifyAsync(debit, category: leisure);

        var draft = (await H.AskAsync(m => m.Send(new Web.Application.Commands.Rules.ProposeApplyAllRules(Ui), Ct))).Value!;
        await ApplyAsync(draft.Id);

        (await H.TransactionAsync(debit)).CategoryId.ShouldBe(leisure);
        var partner = await H.TransactionAsync(credit);
        (partner.CategoryId, partner.MovementType).ShouldBe((null, MovementType.Income));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APostSync_PairsTheNewMovementWithTheLegAnEarlierSyncOfAnotherAccountBrought_AndOnlyOnce()
    {
        var transfers = await CategoryIdAsync("internal_transfer");
        var second = await H.AddAccountAsync();
        var first = await H.AddTransactionAsync("TRASPASO", -1500m, "2026-05-02");
        await H.RunPostSyncAsync(null, first);
        (await H.TransactionAsync(first)).MovementType.ShouldBe(MovementType.Expense); // alone it is only a debit

        var arrives = await H.AddTransactionAsync("ALEJANDRO TAMAYO CASTILLO", 1500m, "2026-05-02", account: second);
        await H.RunPostSyncForAsync(second, null, arrives);

        await AssertTransferAsync(first, transfers);
        await AssertTransferAsync(arrives, transfers);
        var sets = await H.QueryAsync(db => db.ChangeSets.AsNoTracking().Where(c => c.Kind == ChangeSetKind.PostSync).CountAsync(Ct));
        await H.RunPostSyncForAsync(second, null, arrives);
        (await H.QueryAsync(db => db.ChangeSets.AsNoTracking().Where(c => c.Kind == ChangeSetKind.PostSync).CountAsync(Ct))).ShouldBe(sets);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APostSync_DoesNotReachBackToPairTwoOldMovements()
    {
        var second = await H.AddAccountAsync();
        var oldDebit = await H.AddTransactionAsync("TRASPASO", -90m, "2026-01-10");
        var oldCredit = await H.AddTransactionAsync("TRASPASO", 90m, "2026-01-10", account: second);
        var unrelated = await H.AddTransactionAsync("Cafe", -3m, "2026-01-10");

        await H.RunPostSyncAsync(null, unrelated);

        foreach (var id in new[] { oldDebit, oldCredit })
        {
            var row = await H.TransactionAsync(id);
            (row.CategoryId, row.MovementType).ShouldNotBe((await CategoryIdAsync("internal_transfer"), MovementType.InternalTransfer));
            row.ClassificationSource.ShouldBeNull();
        }
    }
}

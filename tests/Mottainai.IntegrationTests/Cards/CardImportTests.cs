using System.Text;
using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Classification;
using Mottainai.IntegrationTests.Dashboard;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Cards;
using Mottainai.Web.Application.Commands.Attention;
using Mottainai.Web.Application.Commands.BankAccounts;
using Mottainai.Web.Application.Commands.Cards;
using Mottainai.Web.Application.Commands.Dashboard;
using Mottainai.Web.Application.Commands.Rules;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Cards;

/// <summary>An imported card (docs/credit-cards.md): its purchases count, the bank charge that pays them does not, and importing a file again adds nothing.</summary>
[Trait("Category", "Integration")]
public class CardImportTests(PostgresFixture postgres) : DashboardTestBase(postgres)
{
    private static readonly byte[] February = Statement("03/02/2026;SHOP A;30", "10/02/2026;FLIGHT;20", "10/02/2026;FLIGHT;20");

    private static byte[] Statement(params string[] lines) => Encoding.UTF8.GetBytes(string.Join('\n', lines));

    private async Task<Guid> CreateCardAsync()
    {
        var created = await H.AskAsync(m => m.Send(new CreateCard(H.AccountId, "Card", "mastercard"), Ct));
        created.IsSuccess.ShouldBeTrue(created.Code);

        return created.Value;
    }

    private async Task<CardImportDto> ImportAsync(Guid card, byte[] file, bool save = true)
    {
        var result = await H.AskAsync(m => m.Send(new ImportCardStatement(card, file, null, null, save), Ct));
        result.IsSuccess.ShouldBeTrue(result.Code);

        return result.Value!;
    }

    private Task<Guid> BillAsync(decimal amount, string date) => H.AddTransactionAsync("MASTERCARD", -amount, date);

    private async Task<decimal> SpendingAsync() => Eur(await OverviewAsync(Scope("2026-02-01", "2026-03-31"))).Period.Spending;

    private Task<List<Guid>> LinkedChargesAsync() => H.QueryAsync(db => db.Transactions.Where(t => t.CardAccountId != null).Select(t => t.Id).ToListAsync(Ct));

    [Fact]
    public async Task APreview_ChangesNothing_AndProposesTheDatesTheBillExplains()
    {
        await BillAsync(70m, "2026-03-01");
        var card = await CreateCardAsync();

        var preview = await ImportAsync(card, February, save: false);

        preview.New.ShouldBe(3);
        preview.ChargesIgnoredFrom.ShouldBe(D("2026-03-01"));
        preview.PurchasesFrom.ShouldBe(D("2026-02-03"));
        preview.Charges.ShouldHaveSingleItem().Status.ShouldBe("Matched");
        (await SpendingAsync()).ShouldBe(70m);
        (await LinkedChargesAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task ThePurchasesCount_AndTheBillDoesNot_InEveryTotal()
    {
        var bill = await BillAsync(70m, "2026-03-01");
        var earlier = await BillAsync(55m, "2026-02-01");
        var card = await CreateCardAsync();

        await ImportAsync(card, February);

        (await LinkedChargesAsync()).ShouldBe([bill]);
        (await LinkedChargesAsync()).ShouldNotContain(earlier); // billed before the file: it stays counted
        (await SpendingAsync()).ShouldBe(70m + 55m);
        var flow = await H.AskAsync(m => m.Send(new GetMoneyFlow(Scope("2026-02-01", "2026-03-31")), Ct));
        flow.Value!.Currencies.Single().Lines.Single(l => l.Kind == "Spending").Amount.ShouldBe(-125m);
    }

    [Fact]
    public async Task OverlappingFiles_AddOnlyWhatIsNew_AndKeepIdenticalPurchases()
    {
        await BillAsync(70m, "2026-03-01");
        var card = await CreateCardAsync();

        (await ImportAsync(card, February)).New.ShouldBe(3);
        var again = await ImportAsync(card, February);
        var wider = await ImportAsync(card, Statement("10/02/2026;FLIGHT;20", "10/02/2026;FLIGHT;20", "10/02/2026;FLIGHT;20", "05/03/2026;SHOP B;5"));

        again.New.ShouldBe(0);
        again.AlreadyPresent.ShouldBe(3);
        wider.New.ShouldBe(2); // a third identical flight and the new shop
        (await H.QueryAsync(db => db.Transactions.CountAsync(t => t.BankAccountId == card, Ct))).ShouldBe(5);
    }

    [Fact]
    public async Task ARuleOnTheBill_AppliedToTheHistory_ChangesNoTotalAndKeepsTheLink()
    {
        var bill = await BillAsync(70m, "2026-03-01");
        var card = await CreateCardAsync();
        await ImportAsync(card, February);
        var before = await SpendingAsync();
        var travel = await CategoryIdAsync("groceries.supermarket");
        await SaveRuleAsync("Bill", Contains("mastercard"), $$"""{"setCategory":"{{travel}}","setMovementType":"Expense"}""");

        var draft = await H.AskAsync(m => m.Send(new ProposeApplyAllRules(Ui), Ct));
        var applied = await ApplyAsync(draft.Value!.Id);
        (await H.TransactionAsync(bill)).CategoryId.ShouldBe(travel); // the rule did reach the bill
        (await LinkedChargesAsync()).ShouldBe([bill]);
        (await SpendingAsync()).ShouldBe(before);
    }

    [Fact]
    public async Task ABillThatSyncsLater_IsLinked_AndAsksForItsStatement()
    {
        await BillAsync(70m, "2026-03-01");
        var card = await CreateCardAsync();
        await ImportAsync(card, February);
        var before = await SpendingAsync();

        var later = await BillAsync(12m, "2026-03-20");
        await H.RunPostSyncAsync(null, later);

        (await LinkedChargesAsync()).ShouldContain(later);
        (await SpendingAsync()).ShouldBe(before);
        var attention = await H.AskAsync(m => m.Send(new GetAttention(), Ct));
        attention.ShouldContain(a => a.Kind == "card" && a.AccountId == card);
    }

    [Fact]
    public async Task ATextNoChargeCarries_IsSaidInThePreview()
    {
        await BillAsync(70m, "2026-03-01");
        var created = await H.AskAsync(m => m.Send(new CreateCard(H.AccountId, "Card", "mastercrad"), Ct));

        var preview = await ImportAsync(created.Value, February, save: false);

        preview.BillFound.ShouldBeFalse();
    }

    [Fact]
    public async Task AJointAccountsCard_SplitsItsPurchasesByShare()
    {
        var (member, joint) = await AddMemberWithJointAccountAsync();
        await H.AddTransactionAsync("MASTERCARD", -70m, "2026-03-01", account: joint);
        var created = await H.AskAsync(m => m.Send(new CreateCard(joint, "Joint card", "mastercard"), Ct));

        await ImportAsync(created.Value, February);

        Eur(await OverviewAsync(Scope("2026-02-01", "2026-03-31", holder: member))).Period.Spending.ShouldBe(35m);
        Eur(await OverviewAsync(Scope("2026-02-01", "2026-03-31", holder: H.UserId))).Period.Spending.ShouldBe(35m);
    }

    [Fact]
    public async Task AnIbanInAConcept_IsStoredMasked_AndStillNotImportedTwice()
    {
        var file = Statement("03/02/2026;PAGO ES9121000418450200051332;30");
        var card = await CreateCardAsync();

        await ImportAsync(card, file);
        var again = await ImportAsync(card, file);

        again.New.ShouldBe(0);
        var description = await H.QueryAsync(db => db.Transactions.Where(t => t.BankAccountId == card).Select(t => t.Description).SingleAsync(Ct));
        description.ShouldNotBeNull().ShouldNotContain("450200051332");
    }

    [Fact]
    public async Task ARefund_KeepsTheTypeRefund()
    {
        var card = await CreateCardAsync();

        await ImportAsync(card, Statement("04/02/2026;SHOP A;-30"));

        var row = await H.QueryAsync(db => db.Transactions.AsNoTracking().SingleAsync(t => t.BankAccountId == card, Ct));
        row.MovementType.ShouldBe(MovementType.Refund);
        row.CategoryId.ShouldBe(await CategoryIdAsync("refunds"));
    }

    [Fact]
    public async Task ABillThatSyncs_IsNeverPairedWithAnUnrelatedCredit()
    {
        var card = await CreateCardAsync();
        await BillAsync(70m, "2026-03-01");
        await ImportAsync(card, February);
        var other = await H.AddAccountAsync();
        var credit = await H.AddTransactionAsync("FROM A FRIEND", 12m, "2026-03-20", account: other);
        var bill = await BillAsync(12m, "2026-03-20");

        await H.RunPostSyncAsync(null, bill);

        (await H.TransactionAsync(credit)).MovementType.ShouldNotBe(MovementType.InternalTransfer);
        (await LinkedChargesAsync()).ShouldContain(bill);
    }

    [Fact]
    public async Task TwoCardsOfOneAccount_CannotShareABillText()
    {
        await CreateCardAsync();

        var second = await H.AskAsync(m => m.Send(new CreateCard(H.AccountId, "Second", "Master"), Ct));

        second.Code.ShouldBe("card-text-in-use");
    }

    [Fact]
    public async Task ARefund_IsNotIncome()
    {
        var card = await CreateCardAsync();

        await ImportAsync(card, Statement("03/02/2026;SHOP A;30", "04/02/2026;SHOP A;-30"));

        var current = Eur(await OverviewAsync(Scope("2026-02-01", "2026-02-28"))).Period;
        current.Income.ShouldBe(0m);
        current.Spending.ShouldBe(0m);
    }

    [Fact]
    public async Task DeletingTheCard_BringsTheBillBack()
    {
        await BillAsync(70m, "2026-03-01");
        var card = await CreateCardAsync();
        await ImportAsync(card, February);

        var deleted = await H.AskAsync(m => m.Send(new DeleteCard(card), Ct));

        deleted.IsSuccess.ShouldBeTrue(deleted.Code);
        (await LinkedChargesAsync()).ShouldBeEmpty();
        (await SpendingAsync()).ShouldBe(70m);
        (await H.QueryAsync(db => db.BankAccounts.AnyAsync(a => a.Id == card, Ct))).ShouldBeFalse();
    }

    [Fact]
    public async Task OnlyAnOwner_DeletesACard_EvenIfAMemberMakesThemselvesItsHolder()
    {
        var card = await CreateCardAsync();
        var (member, _) = await AddMemberWithJointAccountAsync();
        (await H.AskAsync(m => m.Send(new UpdateBankAccount(card, "Card", "Card", true, [new HolderShare(member, 1m)]), Ct))).IsSuccess.ShouldBeTrue();

        using (Database.AsTenant(H.TenantId))
        {
            await using var db = Database.NewContext();
            var handler = new DeleteCardHandler(db, new CardChargeLinker(db), new TestCurrentUser(member, H.TenantId, isOwner: false), H.Clock);

            (await handler.Handle(new DeleteCard(card), Ct)).Kind.ShouldBe(ErrorKind.Forbidden);
        }

        (await H.QueryAsync(db => db.BankAccounts.AnyAsync(a => a.Id == card, Ct))).ShouldBeTrue();
    }

    [Fact]
    public async Task AnImportedCard_StaysACard()
    {
        var card = await CreateCardAsync();

        var result = await H.AskAsync(m => m.Send(new UpdateBankAccount(card, "x", "Current", true, []), Ct));

        result.Code.ShouldBe("invalid-account");
    }

    [Fact]
    public async Task AnotherFamily_CannotReachTheCard_NorPayFromThisAccount()
    {
        var card = await CreateCardAsync();
        await using var other = await ClassificationHarness.CreateAsync(Database, "Family B");

        var read = await other.AskAsync(m => m.Send(new GetCard(card), Ct));
        var import = await other.AskAsync(m => m.Send(new ImportCardStatement(card, February, null, null, true), Ct));
        var create = await other.AskAsync(m => m.Send(new CreateCard(H.AccountId, "Card", "mastercard"), Ct));

        read.Kind.ShouldBe(ErrorKind.NotFound);
        import.Kind.ShouldBe(ErrorKind.NotFound);
        create.Kind.ShouldBe(ErrorKind.NotFound);
    }
}

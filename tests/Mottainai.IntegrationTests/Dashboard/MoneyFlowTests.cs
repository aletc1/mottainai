using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Dashboard;
using Mottainai.Web.Application.Commands.Trees;
using Mottainai.Web.Application.Dashboard;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Dashboard;

/// <summary>"Where did the money go?": the steps from income to the change in cash, which is the signed sum of every booked movement.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class MoneyFlowTests(PostgresFixture postgres) : DashboardTestBase(postgres)
{
    private async Task<MoneyFlowDto> FlowAsync(DashboardScope? scope = null)
    {
        var result = await H.AskAsync(m => m.Send(new GetMoneyFlow(scope ?? Scope("2026-03-01", "2026-03-31")), Ct));
        result.IsSuccess.ShouldBeTrue(result.Code);

        return result.Value!;
    }

    private static decimal Amount(CurrencyMoneyFlowDto flow, string kind, string? name = null) =>
        flow.Lines.Single(l => l.Kind == kind && (name is null || l.Name == name)).Amount;

    private async Task<Guid> LoanCategoryAsync()
    {
        var created = await H.AskAsync(m => m.Send(new CreateNode(TreeKind.Category, null, "Préstamo bancario", null, CategoryKind.Transfer, null, null, Ui), Ct));
        created.IsSuccess.ShouldBeTrue(created.Code);

        return created.Value!.Id;
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheLines_AddUpToTheChangeInCash_WhichIsTheSignedSumOfEveryBookedMovement()
    {
        var loan = await LoanCategoryAsync();
        var investments = await CategoryIdAsync("savings_investments.investments");
        var internalTransfer = await CategoryIdAsync("internal_transfer");
        await AddAsync(1000m, "2026-03-02", await CategoryIdAsync("income.salary"));
        await AddAsync(-100m, "2026-03-03", await CategoryIdAsync("groceries.supermarket"));
        await AddAsync(25m, "2026-03-04"); // an uncategorised credit is income
        await AddAsync(-60m, "2026-03-05"); // an uncategorised debit is spending
        await AddAsync(-400m, "2026-03-06", investments);
        await AddAsync(300m, "2026-03-07", loan); // a loan received
        await AddAsync(-20m, "2026-03-08", loan, MovementType.DebtPayment); // a repayment booked in the loan category
        await AddAsync(-50m, "2026-03-09", internalTransfer, MovementType.InternalTransfer); // one side of a transfer to an account that is not connected
        await AddAsync(-9m, "2026-03-10", await CategoryIdAsync("groceries.supermarket"), status: TransactionStatus.Pending);
        await AddAsync(-70m, "2026-02-28", await CategoryIdAsync("groceries.supermarket")); // outside the period

        var flow = (await FlowAsync()).Currencies.Single();

        Amount(flow, "Income").ShouldBe(1025m);
        Amount(flow, "Spending").ShouldBe(-160m);
        Amount(flow, "Net").ShouldBe(865m); // the same figure as the home page's net savings
        Amount(flow, "Saving", "Inversión").ShouldBe(-400m);
        Amount(flow, "Transfer", "Préstamo bancario").ShouldBe(280m);
        Amount(flow, "OwnAccounts").ShouldBe(-50m);
        Amount(flow, "Change").ShouldBe(695m);
        // 1000 - 100 + 25 - 60 - 400 + 300 - 20 - 50: every booked movement of the period, pending and out-of-period ones left out.
        var booked = await H.QueryAsync(db => db.Transactions.Where(t => t.Status == TransactionStatus.Booked && t.BookingDate >= D("2026-03-01") && t.BookingDate <= D("2026-03-31")).SumAsync(t => t.Amount.Amount, Ct));
        Amount(flow, "Change").ShouldBe(booked);
        flow.Lines.Where(l => l.Kind is not ("Income" or "Spending" or "Change")).Sum(l => l.Amount).ShouldBe(Amount(flow, "Change"));
        flow.Pending.ShouldBe(new PendingDto(1, -9m));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ATransferTree_IsALineEvenAtNothing_AndTheSavingsAreSplitByTheChildOfTheirRoot()
    {
        await LoanCategoryAsync();
        await AddAsync(-300m, "2026-03-05", await CategoryIdAsync("savings_investments.investments"));
        await AddAsync(-100m, "2026-03-06", await CategoryIdAsync("savings_investments.savings"));
        await AddAsync(-50m, "2026-03-07", await CategoryIdAsync("savings_investments")); // on the root itself

        var flow = (await FlowAsync()).Currencies.Single();

        flow.Lines.Where(l => l.Kind == "Saving").Select(l => (l.Name, l.Amount)).Order().ShouldBe([("Ahorro", -100m), ("Ahorro e inversión", -50m), ("Inversión", -300m)]);
        Amount(flow, "Transfer", "Préstamo bancario").ShouldBe(0m);
        flow.Lines.Where(l => l.Kind == "Transfer").ShouldNotContain(l => l.Name == "Transferencias internas");
        Amount(flow, "OwnAccounts").ShouldBe(0m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TransfersBetweenOwnAccounts_AreOneLine_WhateverTheyAreCategorisedAs()
    {
        var internalTransfer = await CategoryIdAsync("internal_transfer");
        await AddAsync(-200m, "2026-03-05", internalTransfer, MovementType.InternalTransfer);
        await AddAsync(200m, "2026-03-05", internalTransfer, MovementType.InternalTransfer);
        await AddAsync(-30m, "2026-03-06", await CategoryIdAsync("groceries.supermarket"), MovementType.InternalTransfer); // typed as one, filed elsewhere
        await AddAsync(-15m, "2026-03-07", internalTransfer, MovementType.Expense); // filed there but not typed

        var flow = (await FlowAsync()).Currencies.Single();

        Amount(flow, "OwnAccounts").ShouldBe(-45m);
        Amount(flow, "Spending").ShouldBe(0m);
        Amount(flow, "Change").ShouldBe(-45m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EveryCurrency_HasItsOwnSteps_NeverAddedToTheOthers()
    {
        await AddAsync(100m, "2026-03-05", await CategoryIdAsync("income.salary"));
        await AddAsync(700m, "2026-03-05", await CategoryIdAsync("income.salary"), currency: "DKK");

        var flows = (await FlowAsync()).Currencies;

        flows.Select(f => f.Currency).ShouldBe(["DKK", "EUR"]);
        Amount(flows.Single(f => f.Currency == "DKK"), "Change").ShouldBe(700m);
        Amount(flows.Single(f => f.Currency == "EUR"), "Change").ShouldBe(100m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnInvalidPeriod_IsRefused()
    {
        var result = await H.AskAsync(m => m.Send(new GetMoneyFlow(Scope("2026-03-31", "2026-03-01")), Ct));

        result.IsSuccess.ShouldBeFalse();
        result.Code.ShouldBe("invalid-filter");
    }
}

using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Dashboard;
using Mottainai.Web.Application.Commands.Transactions;
using Mottainai.Web.Application.Dashboard;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Dashboard;

/// <summary>"Fixed, essential, discretionary" as a filter: the explorer and the movement list must read it exactly as the split on the home page does.</summary>
public class NatureFilterTests(PostgresFixture postgres) : DashboardTestBase(postgres)
{
    private async Task SeedAsync()
    {
        await AddAsync(-600m, "2026-03-05", await CategoryIdAsync("housing.rent")); // Fixed
        await AddAsync(-250m, "2026-03-06", await CategoryIdAsync("groceries.supermarket")); // Essential
        await AddAsync(-50m, "2026-03-07", await CategoryIdAsync("housing.furniture")); // Discretionary
        await AddAsync(-20m, "2026-03-08"); // uncategorised debit: no nature
        await AddAsync(15m, "2026-03-09"); // uncategorised credit: income, never spending
        await AddAsync(1000m, "2026-03-10", await CategoryIdAsync("income.salary")); // an income category has no nature either
    }

    /// <summary>Income tax follows income: the nature the family gives it, so what it adds up to is the split's fourth part and not the fixed one.</summary>
    private async Task SeedVariableAsync()
    {
        var irpf = await CategoryIdAsync("taxes.irpf");
        await H.QueryAsync(async db =>
        {
            (await db.Categories.FirstAsync(c => c.Id == irpf, Ct)).Nature = CategoryNature.Variable;
            await db.SaveChangesAsync(Ct);

            return 0;
        });
        await AddAsync(-300m, "2026-03-13", irpf);
    }

    private async Task<CurrencyBreakdownDto> FilteredAsync(NatureFilter nature) =>
        (await H.AskAsync(m => m.Send(new GetCategoryBreakdown(Scope("2026-03-01", "2026-03-31"), nature), Ct))).Value!.Currencies.Single();

    private async Task<List<decimal>> MovementsAsync(string nature, string? sign = null)
    {
        var page = await H.AskAsync(m => m.Send(new ListTransactions(null, null, D("2026-03-01"), D("2026-03-31"), null, "Booked", 1, 100, Sign: sign) { Nature = nature }, Ct));
        page.IsSuccess.ShouldBeTrue(page.Code);

        return [.. page.Value!.Items.Select(t => t.Amount).Order()];
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheBreakdown_KeepsOnlyThatNature_ButTheTotalsStayThoseOfThePeriod()
    {
        await SeedAsync();

        var fixedOnly = await FilteredAsync(NatureFilter.Fixed);

        fixedOnly.Nodes.Select(n => n.Name).Order().ShouldBe(["Alquiler", "Vivienda"]);
        fixedOnly.Nodes.Single(n => n.Name == "Vivienda").Net.ShouldBe(-600m); // the discretionary furniture under the same parent is left out
        fixedOnly.Totals.Spending.ShouldBe(920m); // 600 + 250 + 50 + 20: not just the fixed part
        fixedOnly.Nature.Fixed.ShouldBe(600m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Variable_IsItsOwnPart_AndLeavesTheFixedOneAlone()
    {
        await SeedAsync();
        await SeedVariableAsync();

        var variable = await FilteredAsync(NatureFilter.Variable);

        variable.Nature.Variable.ShouldBe(300m);
        variable.Nature.Fixed.ShouldBe(600m); // income tax is not fixed spending
        variable.Nodes.Select(n => n.Name).ShouldBe(["Impuestos", "IRPF / AEAT"], ignoreOrder: true);
        // The five parts add up to the spending of the period: 600 + 250 + 50 + 300 + 20.
        (variable.Nature.Fixed + variable.Nature.Essential + variable.Nature.Discretionary + variable.Nature.Variable + variable.Nature.Unassigned).ShouldBe(variable.Totals.Spending);
        (await MovementsAsync("variable")).ShouldBe([-300m]);
        (await MovementsAsync("fixed")).ShouldBe([-600m]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Unassigned_IsTheUncategorisedDebits_AndNeverAnIncomeOrTransferCategory()
    {
        await SeedAsync();

        var unassigned = await FilteredAsync(NatureFilter.Unassigned);

        unassigned.Nodes.ShouldAllBe(n => n.Kind == "Uncategorised");
        unassigned.Nodes.Single().Debits.ShouldBe(-20m);
        unassigned.Nodes.ShouldNotContain(n => n.Name == "Ingresos" || n.Name == "Nómina");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheMovementList_AndTheSplitAgree_ForEveryNature()
    {
        await SeedAsync();

        (await MovementsAsync("fixed")).ShouldBe([-600m]);
        (await MovementsAsync("essential")).ShouldBe([-250m]);
        (await MovementsAsync("discretionary")).ShouldBe([-50m]);
        // Unassigned takes the uncategorised debit but not the uncategorised credit, and not the income category.
        (await MovementsAsync("unassigned")).ShouldBe([-20m]);
        (await MovementsAsync("Unassigned", sign: "debit")).ShouldBe([-20m]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Unassigned_TakesNeitherCreditsOnTheUncategorisedNode_NorInternalTransfers()
    {
        await SeedAsync();
        var uncategorised = await CategoryIdAsync(Mottainai.Web.Domain.Categories.ProtectedCategories.Uncategorised);
        await AddAsync(30m, "2026-03-11", uncategorised); // a credit on the "Sin categorizar" node is not spending
        await AddAsync(-40m, "2026-03-12", await CategoryIdAsync("groceries.supermarket"), MovementType.InternalTransfer); // an own-account transfer is not spending whatever its category says

        // The list reads the nature exactly as the split does: same movements as before the two extra rows.
        (await MovementsAsync("unassigned")).ShouldBe([-20m]);
        (await MovementsAsync("essential")).ShouldBe([-250m]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ANatureAndACategory_AreIntersected()
    {
        await SeedAsync();
        var housing = await CategoryIdAsync("housing");

        var page = await H.AskAsync(m => m.Send(new ListTransactions(null, null, null, null, null, "Booked", 1, 100, CategoryId: housing) { Nature = "discretionary" }, Ct));

        page.Value!.Items.Select(t => t.Amount).ShouldBe([-50m]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ANameThatIsNotANature_IsRefused()
    {
        var page = await H.AskAsync(m => m.Send(new ListTransactions(null, null, null, null, null, null, 1, 50) { Nature = "luxury" }, Ct));

        page.IsSuccess.ShouldBeFalse();
        page.Code.ShouldBe("invalid-filter");
    }
}

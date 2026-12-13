using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Dashboard;
using Mottainai.Web.Application.Commands.Transactions;
using Mottainai.Web.Application.Dashboard;

namespace Mottainai.IntegrationTests.Dashboard;

/// <summary>"Fixed, essential, discretionary" as a filter: the explorer and the movement list must read it exactly as the split on the home page does.</summary>
[Collection(PostgresCollectionDefinition.Name)]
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

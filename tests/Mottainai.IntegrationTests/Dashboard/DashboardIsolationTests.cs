using Mottainai.IntegrationTests.Classification;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Dashboard;

namespace Mottainai.IntegrationTests.Dashboard;

/// <summary>Family B reads the dashboard while family A has data: it never sees a cent of it.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class DashboardIsolationTests(PostgresFixture postgres) : DashboardTestBase(postgres)
{
    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnotherFamily_SeesNothingOfThisOnes_InTheOverview_OrTheBreakdown()
    {
        await AddAsync(-123m, "2026-03-05", await CategoryIdAsync("groceries.supermarket"));
        await AddAsync(3000m, "2026-03-01", await CategoryIdAsync("income.salary"));
        await using var other = await ClassificationHarness.CreateAsync(Database, "Family B");
        other.Clock.Now = Today;

        var overview = await other.AskAsync(m => m.Send(new GetDashboardOverview(Scope("2026-03-01", "2026-03-31")), Ct));
        var breakdown = await other.AskAsync(m => m.Send(new GetCategoryBreakdown(Scope("2026-03-01", "2026-03-31")), Ct));
        var mine = Eur(await OverviewAsync());

        overview.Value!.Currencies.ShouldBeEmpty();
        overview.Value.HistoryStart.ShouldBeNull();
        breakdown.Value!.Currencies.ShouldBeEmpty();
        (mine.Period.Income, mine.Period.Spending).ShouldBe((3000m, 123m));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnotherFamilysHolderId_GivesNothing_NotThisFamilysFigures()
    {
        await AddAsync(-123m, "2026-03-05", await CategoryIdAsync("groceries.supermarket"));
        await using var other = await ClassificationHarness.CreateAsync(Database, "Family B");
        other.Clock.Now = Today;
        await other.AddTransactionAsync("b", -7m, "2026-03-05");

        // B asks for A's person: that person holds none of B's accounts.
        var overview = await other.AskAsync(m => m.Send(new GetDashboardOverview(Scope("2026-03-01", "2026-03-31", H.UserId)), Ct));

        overview.Value!.Currencies.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnotherFamily_SeesNothingOfThisOnes_InTheMoneyFlow_OrWithANatureFilter()
    {
        await AddAsync(-123m, "2026-03-05", await CategoryIdAsync("groceries.supermarket"));
        await AddAsync(-50m, "2026-03-06", await CategoryIdAsync("internal_transfer"), Web.Domain.Enums.MovementType.InternalTransfer);
        await using var other = await ClassificationHarness.CreateAsync(Database, "Family B");
        other.Clock.Now = Today;

        var flow = await other.AskAsync(m => m.Send(new GetMoneyFlow(Scope("2026-03-01", "2026-03-31")), Ct));
        var filtered = await other.AskAsync(m => m.Send(new GetCategoryBreakdown(Scope("2026-03-01", "2026-03-31"), Web.Application.Dashboard.NatureFilter.Essential), Ct));
        var movements = await other.AskAsync(m => m.Send(new Web.Application.Commands.Transactions.ListTransactions(null, null, null, null, null, null, 1, 50) { Nature = "essential" }, Ct));

        flow.Value!.Currencies.ShouldBeEmpty();
        filtered.Value!.Currencies.ShouldBeEmpty();
        movements.Value!.Items.ShouldBeEmpty();
    }
}

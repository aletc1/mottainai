using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Dashboard;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Dashboard;

/// <summary>The spending explorer's single answer: the tree rolled up, with the same rules as the home page.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class CategoryBreakdownTests(PostgresFixture postgres) : DashboardTestBase(postgres)
{
    private static BreakdownNodeDto Node(CurrencyBreakdownDto eur, string name) => eur.Nodes.Single(n => n.Name == name);

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EveryNode_IsTheSumOfItsSubtree_AndItsChildrenAddUpToIt()
    {
        var salary = await NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var taxes = await NodeAsync(TreeKind.Category, "Housekeeping/Taxes");
        var social = await NodeAsync(TreeKind.Category, "Housekeeping/Taxes/Social");
        var housekeeping = (await H.QueryAsync(db => db.Categories.SingleAsync(c => c.Name == "Housekeeping", Ct))).Id;
        await AddAsync(-900m, "2026-03-05", salary);
        await AddAsync(-250m, "2026-03-06", taxes);
        await AddAsync(-50m, "2026-03-07", social);
        await AddAsync(-20m, "2026-03-08", housekeeping);

        var eur = (await BreakdownAsync()).Currencies.Single();

        var root = Node(eur, "Housekeeping");
        (root.Net, root.OwnNet, root.Count, root.OwnCount, root.ParentId).ShouldBe((-1220m, -20m, 4, 1, null));
        var children = eur.Nodes.Where(n => n.ParentId == root.Id).ToList();
        children.Sum(c => c.Net).ShouldBe(root.Net - root.OwnNet);
        (Node(eur, "Taxes").Net, Node(eur, "Taxes").OwnNet).ShouldBe((-300m, -250m));
        Node(eur, "Social").ParentId.ShouldBe(taxes);
        eur.Totals.Spending.ShouldBe(1220m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task OnlyNodesWithMovements_AreListed_AndTransfersAreLeftOut()
    {
        await AddAsync(-10m, "2026-03-05", await CategoryIdAsync("groceries.supermarket"));
        await AddAsync(-300m, "2026-03-06", await CategoryIdAsync("internal_transfer"), MovementType.InternalTransfer);

        var eur = (await BreakdownAsync()).Currencies.Single();

        eur.Nodes.Select(n => n.Name).Order().ShouldBe(["Alimentación", "Supermercado"]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheUncategorisedPart_IsOneNode_ThatCountsBySign()
    {
        var uncategorisedNode = await CategoryIdAsync("uncategorised");
        await AddAsync(-20m, "2026-03-05"); // no category at all
        await AddAsync(-10m, "2026-03-06", uncategorisedNode);
        await AddAsync(15m, "2026-03-07"); // an uncategorised credit

        var eur = (await BreakdownAsync()).Currencies.Single();

        var node = eur.Nodes.Single(n => n.Kind == "Uncategorised");
        (node.Id, node.Count, node.Debits, node.Credits, node.Net).ShouldBe((uncategorisedNode, 3, -30m, 15m, -15m));
        eur.Nodes.Count(n => n.Kind == "Uncategorised").ShouldBe(1);
        (eur.Totals.Income, eur.Totals.Spending).ShouldBe((15m, 30m));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARefund_NetsAgainstItsCategory()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        await AddAsync(-100m, "2026-03-05", groceries);
        await AddAsync(30m, "2026-03-06", groceries, MovementType.Refund);

        var eur = (await BreakdownAsync()).Currencies.Single();

        Node(eur, "Supermercado").Net.ShouldBe(-70m);
        eur.Totals.Spending.ShouldBe(70m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Nodes_CarryTheirEffectiveNature_AndTheSpendingIsSplitByIt()
    {
        await AddAsync(-600m, "2026-03-05", await CategoryIdAsync("housing.rent")); // Fixed
        await AddAsync(-250m, "2026-03-06", await CategoryIdAsync("groceries.supermarket")); // Essential
        await AddAsync(-50m, "2026-03-07", await CategoryIdAsync("housing.furniture")); // Discretionary, under a Fixed parent

        var eur = (await BreakdownAsync()).Currencies.Single();

        (eur.Nature.Fixed, eur.Nature.Essential, eur.Nature.Discretionary, eur.Nature.Unassigned).ShouldBe((600m, 250m, 50m, 0m));
        Node(eur, "Mobiliario y hogar").Nature.ShouldBe("Discretionary");
        Node(eur, "Alquiler").Nature.ShouldBe("Fixed");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ThePeriod_LimitsTheNodes_AndThePendingOnesAreApart()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        await AddAsync(-100m, "2026-02-05", groceries);
        await AddAsync(-10m, "2026-03-05", groceries);
        await AddAsync(-5m, "2026-03-06", groceries, status: TransactionStatus.Pending);

        var eur = (await BreakdownAsync()).Currencies.Single();

        Node(eur, "Supermercado").Net.ShouldBe(-10m);
        eur.Pending.ShouldBe(new PendingDto(1, -5m));
    }
}

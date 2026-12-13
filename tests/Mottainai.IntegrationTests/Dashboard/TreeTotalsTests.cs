using Mottainai.IntegrationTests.Classification;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Trees;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Dashboard;

/// <summary>The category and tag pages show, next to a node's movement count, what those movements add up to: booked only, one signed total per currency, directly on the node.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class TreeTotalsTests(PostgresFixture postgres) : DashboardTestBase(postgres)
{
    private async Task<IReadOnlyList<TreeNodeDto>> TreeAsync(TreeKind kind, ClassificationHarness? harness = null)
    {
        var result = await (harness ?? H).AskAsync(m => m.Send(new GetTree(kind, false), Ct));
        result.IsSuccess.ShouldBeTrue(result.Code);

        return result.Value!;
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ACategory_ShowsWhatItsOwnBookedMovementsAddUpTo_PerCurrency_NotPendingOnes_NorItsChildrens()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        var parent = await CategoryIdAsync("groceries");
        await AddAsync(-100m, "2026-03-05", groceries);
        await AddAsync(30m, "2026-03-06", groceries);
        await AddAsync(-700m, "2026-03-07", groceries, currency: "DKK");
        await AddAsync(-9m, "2026-03-08", groceries, status: TransactionStatus.Pending);
        await AddAsync(-1m, "2026-03-09", await CategoryIdAsync("restaurants.dining"));

        var nodes = await TreeAsync(TreeKind.Category);

        var own = nodes.Single(n => n.Id == groceries);
        own.TransactionCount.ShouldBe(4); // the count includes the pending one
        own.BookedTotals.Select(t => (t.Currency, t.Total, t.Count)).ShouldBe([("DKK", -700m, 1), ("EUR", -70m, 2)]);
        nodes.Single(n => n.Id == parent).BookedTotals.ShouldBeEmpty(); // directly on the node: nothing sits on the parent itself
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ATag_ShowsTheTotalOfTheBookedMovementsThatCarryIt()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        var tag = await NodeAsync(TreeKind.Tag, "Casa");
        var a = await AddAsync(-100m, "2026-03-05", groceries);
        var b = await AddAsync(40m, "2026-03-06", groceries);
        var pending = await AddAsync(-9m, "2026-03-07", groceries, status: TransactionStatus.Pending);
        await AddAsync(-500m, "2026-03-08", groceries); // not tagged
        await H.QueryAsync(async db =>
        {
            foreach (var id in new[] { a, b, pending })
            {
                db.TransactionTags.Add(new TransactionTag { TransactionId = id, TagId = tag, Source = TagSource.Manual });
            }

            await db.SaveChangesAsync(Ct);

            return true;
        });

        var node = (await TreeAsync(TreeKind.Tag)).Single(n => n.Id == tag);

        node.BookedTotals.Select(t => (t.Currency, t.Total, t.Count)).ShouldBe([("EUR", -60m, 2)]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task InternalTransfers_AreLeftOutOfTheTotals_ExceptOnANodeOfATransferTree()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        var transfer = await CategoryIdAsync("internal_transfer");
        var tag = await NodeAsync(TreeKind.Tag, "Casa");
        await AddAsync(-100m, "2026-03-05", groceries);
        var own = await AddAsync(-50m, "2026-03-06", groceries, MovementType.InternalTransfer); // by type: out of every other figure, so out here
        await AddAsync(-300m, "2026-03-07", transfer, MovementType.InternalTransfer); // what a Transfer node is about
        await H.QueryAsync(async db =>
        {
            db.TransactionTags.Add(new TransactionTag { TransactionId = own, TagId = tag, Source = TagSource.Manual });
            await db.SaveChangesAsync(Ct);

            return true;
        });

        var categories = await TreeAsync(TreeKind.Category);
        var tags = await TreeAsync(TreeKind.Tag);

        categories.Single(n => n.Id == groceries).BookedTotals.Select(t => t.Total).ShouldBe([-100m]);
        categories.Single(n => n.Id == transfer).BookedTotals.Select(t => t.Total).ShouldBe([-300m]);
        tags.Single(n => n.Id == tag).BookedTotals.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnotherFamily_SeesNoTotalsOfThisOnes()
    {
        await AddAsync(-100m, "2026-03-05", await CategoryIdAsync("groceries.supermarket"));
        await using var other = await ClassificationHarness.CreateAsync(Database, "Family B");

        var nodes = await TreeAsync(TreeKind.Category, other);

        nodes.ShouldAllBe(n => n.BookedTotals.Count == 0);
    }
}

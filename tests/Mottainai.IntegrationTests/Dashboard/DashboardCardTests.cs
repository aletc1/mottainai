using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Classification;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.DashboardCards;
using Mottainai.Web.Application.Commands.Trees;
using Mottainai.Web.Application.Dashboard;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Dashboard;

/// <summary>The family's own cards: what a row adds up to, what it refuses, and that a family only ever reaches its own.</summary>
public class DashboardCardTests(PostgresFixture postgres) : DashboardTestBase(postgres)
{
    private static DashboardCardRowInput Row(string label, Guid? category = null, Guid? tag = null, string? sign = null) => new(label, category, tag, sign);

    private async Task<Guid> CreateAsync(string title, params DashboardCardRowInput[] rows)
    {
        var created = await H.AskAsync(m => m.Send(new CreateDashboardCard(title, rows, Ui), Ct));
        created.IsSuccess.ShouldBeTrue(created.Code);

        return created.Value!.Id;
    }

    private async Task<DashboardCardsDto> CardsAsync(DashboardScope? scope = null)
    {
        var result = await H.AskAsync(m => m.Send(new GetDashboardCards(scope ?? Scope("2026-03-01", "2026-03-31")), Ct));
        result.IsSuccess.ShouldBeTrue(result.Code);

        return result.Value!;
    }

    private async Task TagAsync(Guid transactionId, Guid tagId) =>
        await H.QueryAsync(async db =>
        {
            db.TransactionTags.Add(new TransactionTag { TransactionId = transactionId, TagId = tagId, Source = TagSource.Manual });
            await db.SaveChangesAsync(Ct);

            return true;
        });

    private static decimal Total(CardRowDto row) => row.Totals.Single().Total;

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARow_IsTheMovementsOfItsCategoryAndItsTag_ANetOrOnlyOneDirection()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        var house = await NodeAsync(TreeKind.Tag, "Vivienda en alquiler");
        var inHouse = await AddAsync(-100m, "2026-03-05", groceries);
        await AddAsync(-40m, "2026-03-06", groceries);
        var refund = await AddAsync(30m, "2026-03-07", groceries);
        var other = await AddAsync(-9m, "2026-03-08", await CategoryIdAsync("restaurants.dining"));
        await TagAsync(inHouse, house);
        await TagAsync(refund, house);
        await TagAsync(other, house);
        await CreateAsync("Casa", Row("Net", groceries), Row("Out", groceries, sign: "debit"), Row("In", groceries, sign: "credit"), Row("Tag", tag: house), Row("Both", groceries, house));

        var card = (await CardsAsync()).Cards.Single();

        card.Rows.Select(Total).ShouldBe([-110m, -140m, 30m, -79m, -70m]);
        card.Rows[0].Totals.Single().Count.ShouldBe(3);
        card.Rows[0].CategoryPath.ShouldBe("Alimentación/Supermercado");
        card.Totals.Single().Total.ShouldBe(-369m); // the signed sum of the rows
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task RowsThatShareMovements_SayHowManyAreCountedTwice()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        var tag = await NodeAsync(TreeKind.Tag, "Casa");
        var a = await AddAsync(-100m, "2026-03-05", groceries);
        var b = await AddAsync(-50m, "2026-03-06", groceries);
        await TagAsync(a, tag);
        await TagAsync(b, tag);
        await CreateAsync("Overlap", Row("Category", groceries), Row("Tag", tag: tag));
        await CreateAsync("No overlap", Row("Out", groceries, sign: "debit"), Row("In", groceries, sign: "credit"));

        var cards = (await CardsAsync()).Cards;

        cards.Single(c => c.Title == "Overlap").OverlapCount.ShouldBe(2);
        cards.Single(c => c.Title == "Overlap").AllTimeOverlapCount.ShouldBe(2);
        cards.Single(c => c.Title == "No overlap").AllTimeOverlapCount.ShouldBe(0);
        cards.Single(c => c.Title == "No overlap").OverlapCount.ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task InternalTransfers_OnlyCount_InARowOfATransferCategory()
    {
        var internalTransfer = await CategoryIdAsync("internal_transfer");
        var groceries = await CategoryIdAsync("groceries.supermarket");
        await AddAsync(-200m, "2026-03-05", internalTransfer, MovementType.InternalTransfer);
        await AddAsync(-30m, "2026-03-06", groceries, MovementType.InternalTransfer);
        await AddAsync(-10m, "2026-03-07", groceries);
        await CreateAsync("Transfers", Row("Own accounts", internalTransfer), Row("Groceries", groceries));

        var rows = (await CardsAsync()).Cards.Single().Rows;

        Total(rows[0]).ShouldBe(-200m);
        Total(rows[1]).ShouldBe(-10m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APeriodAndAHolder_LimitTheValues_NotTheDefinition()
    {
        var (member, joint) = await AddMemberWithJointAccountAsync();
        var groceries = await CategoryIdAsync("groceries.supermarket");
        await AddAsync(-100m, "2026-03-05", groceries);
        await AddAsync(-200m, "2026-03-06", groceries, account: joint);
        await AddAsync(-70m, "2026-02-06", groceries);
        await CreateAsync("Food", Row("Groceries", groceries));

        Total((await CardsAsync()).Cards.Single().Rows[0]).ShouldBe(-300m);
        Total((await CardsAsync(Scope("2026-03-01", "2026-03-31", member))).Cards.Single().Rows[0]).ShouldBe(-100m); // half of the joint account
        Total((await CardsAsync(Scope("2026-03-01", "2026-03-31", joint: true))).Cards.Single().Rows[0]).ShouldBe(-200m);
        Total((await CardsAsync(Scope("2026-02-01", "2026-02-28"))).Cards.Single().Rows[0]).ShouldBe(-70m);
        (await CardsAsync(Scope("2026-03-01", "2026-03-31"))).Cards.Single().Rows.Select(r => r.Label).ShouldBe(["Groceries"]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAllTimeColumn_IsTheWholeHistory_WhateverThePeriod_AndStillFollowsTheHolder()
    {
        var (member, joint) = await AddMemberWithJointAccountAsync();
        var groceries = await CategoryIdAsync("groceries.supermarket");
        await AddAsync(-100m, "2026-03-05", groceries);
        await AddAsync(-200m, "2026-03-06", groceries, account: joint);
        await AddAsync(-70m, "2025-02-06", groceries);
        await CreateAsync("Food", Row("Groceries", groceries));

        var march = (await CardsAsync()).Cards.Single();
        var holder = (await CardsAsync(Scope("2026-03-01", "2026-03-31", member))).Cards.Single();
        var empty = (await CardsAsync(Scope("2024-01-01", "2024-01-31"))).Cards.Single();

        march.ShowAllTime.ShouldBeTrue();
        Total(march.Rows[0]).ShouldBe(-300m); // the period's figure is not touched
        march.Rows[0].AllTimeTotals.Single().Total.ShouldBe(-370m);
        march.Rows[0].AllTimeTotals.Single().Count.ShouldBe(3);
        march.AllTimeTotals.Single().Total.ShouldBe(-370m);
        march.AllTimeOverlapCount.ShouldBe(0);
        holder.Rows[0].AllTimeTotals.Single().Total.ShouldBe(-100m); // half of the joint account: the other movements are on accounts the member does not hold
        empty.Rows[0].Totals.ShouldBeEmpty();
        empty.Rows[0].AllTimeTotals.Single().Total.ShouldBe(-370m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ACardCanOptOutOfTheAllTimeColumn_AndBackIn_WithoutTouchingItsRows()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        await AddAsync(-100m, "2026-03-05", groceries);
        var created = await H.AskAsync(m => m.Send(new CreateDashboardCard("Quiet", [Row("Groceries", groceries)], Ui, ShowAllTime: false), Ct));
        created.IsSuccess.ShouldBeTrue(created.Code);
        var id = created.Value!.Id;

        var off = (await CardsAsync()).Cards.Single();
        off.ShowAllTime.ShouldBeFalse();
        off.Rows.Single().AllTimeTotals.ShouldBeEmpty();
        Total(off.Rows.Single()).ShouldBe(-100m);

        (await H.AskAsync(m => m.Send(new UpdateDashboardCard(id, null, null, Ui, ShowAllTime: true), Ct))).IsSuccess.ShouldBeTrue(); // the setting alone is a change
        var on = (await CardsAsync()).Cards.Single();
        on.ShowAllTime.ShouldBeTrue();
        on.Rows.Single().AllTimeTotals.Single().Total.ShouldBe(-100m);
        on.Rows.Select(r => r.Label).ShouldBe(["Groceries"]);

        var again = await H.AskAsync(m => m.Send(new CreateDashboardCard("Default", [Row("Groceries", groceries)], Ui), Ct));
        again.IsSuccess.ShouldBeTrue(again.Code);
        (await CardsAsync()).Cards.Single(c => c.Title == "Default").ShowAllTime.ShouldBeTrue(); // on unless the person turns it off
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ACardWithNoRowsThatMatch_ShowsNothingToAdd_NotAnError()
    {
        await CreateAsync("Empty", Row("Nothing", await CategoryIdAsync("groceries.supermarket")));

        var card = (await CardsAsync()).Cards.Single();

        card.Rows.Single().Totals.ShouldBeEmpty();
        card.Totals.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ABadCard_IsRefused_WithACodeThatSaysWhy()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        var twelveAndOne = Enumerable.Range(0, 13).Select(i => Row($"r{i}", groceries)).ToArray();

        async Task<string?> CodeAsync(string title, params DashboardCardRowInput[] rows) =>
            (await H.AskAsync(m => m.Send(new CreateDashboardCard(title, rows, Ui), Ct))).Code;

        (await CodeAsync("", Row("a", groceries))).ShouldBe("invalid-card");
        (await CodeAsync(new string('x', 61), Row("a", groceries))).ShouldBe("invalid-card");
        (await CodeAsync("No rows")).ShouldBe("invalid-card");
        (await CodeAsync("Too many", twelveAndOne)).ShouldBe("invalid-card");
        (await CodeAsync("No node", Row("a"))).ShouldBe("invalid-card");
        (await CodeAsync("Blank label", Row("  ", groceries))).ShouldBe("invalid-card");
        (await CodeAsync("Long label", Row(new string('x', 41), groceries))).ShouldBe("invalid-card");
        (await CodeAsync("Bad sign", Row("a", groceries, sign: "sideways"))).ShouldBe("invalid-card");
        (await CodeAsync("Unknown node", Row("a", Guid.NewGuid()))).ShouldBe("node-not-found");
        (await CardsAsync()).Cards.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFamily_CanHaveTwentyCards_NotTwentyOne()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        for (var i = 0; i < 20; i++)
        {
            await CreateAsync($"Card {i}", Row("a", groceries));
        }

        var twentyFirst = await H.AskAsync(m => m.Send(new CreateDashboardCard("One more", [Row("a", groceries)], Ui), Ct));

        twentyFirst.Code.ShouldBe("card-limit");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task UpdatingACard_ReplacesItsRows_OrOnlyItsTitle()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        var restaurants = await CategoryIdAsync("restaurants.dining");
        var id = await CreateAsync("Old", Row("a", groceries), Row("b", groceries, sign: "debit"));

        var renamed = await H.AskAsync(m => m.Send(new UpdateDashboardCard(id, "New", null, Ui), Ct));
        var cardAfterRename = (await CardsAsync()).Cards.Single();
        var replaced = await H.AskAsync(m => m.Send(new UpdateDashboardCard(id, null, [Row("only", restaurants)], Ui), Ct));
        var cardAfterReplace = (await CardsAsync()).Cards.Single();

        renamed.IsSuccess.ShouldBeTrue(renamed.Code);
        (cardAfterRename.Title, cardAfterRename.Rows.Count).ShouldBe(("New", 2));
        replaced.IsSuccess.ShouldBeTrue(replaced.Code);
        cardAfterReplace.Title.ShouldBe("New");
        cardAfterReplace.Rows.Select(r => r.Label).ShouldBe(["only"]);
        (await H.QueryAsync(db => db.DashboardCardRows.CountAsync(Ct))).ShouldBe(1);
        (await H.AskAsync(m => m.Send(new UpdateDashboardCard(Guid.NewGuid(), "x", null, Ui), Ct))).Code.ShouldBe("card-not-found");
        (await H.AskAsync(m => m.Send(new UpdateDashboardCard(id, "", null, Ui), Ct))).Code.ShouldBe("invalid-card");
        (await H.AskAsync(m => m.Send(new UpdateDashboardCard(id, null, null, Ui), Ct))).Code.ShouldBe("invalid-card"); // nothing to change is a mistake, not an update
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task DeletingACard_RemovesItAndItsRows_AndTouchesNoMovement()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        await AddAsync(-100m, "2026-03-05", groceries);
        var id = await CreateAsync("Food", Row("a", groceries), Row("b", groceries));

        var deleted = await H.AskAsync(m => m.Send(new DeleteDashboardCard(id, Ui), Ct));

        deleted.IsSuccess.ShouldBeTrue(deleted.Code);
        (await CardsAsync()).Cards.ShouldBeEmpty();
        (await H.QueryAsync(db => db.DashboardCardRows.CountAsync(Ct))).ShouldBe(0);
        (await H.QueryAsync(db => db.Transactions.CountAsync(Ct))).ShouldBe(1);
        (await H.AskAsync(m => m.Send(new DeleteDashboardCard(id, Ui), Ct))).Code.ShouldBe("card-not-found");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Reordering_PutsTheNamedCardsFirst_AndKeepsTheRest()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        var a = await CreateAsync("A", Row("x", groceries));
        var b = await CreateAsync("B", Row("x", groceries));
        var c = await CreateAsync("C", Row("x", groceries));

        var reordered = await H.AskAsync(m => m.Send(new ReorderDashboardCards([c, a], Ui), Ct));

        reordered.IsSuccess.ShouldBeTrue(reordered.Code);
        (await CardsAsync()).Cards.Select(x => x.Title).ShouldBe(["C", "A", "B"]);
        (await H.AskAsync(m => m.Send(new ReorderDashboardCards([Guid.NewGuid()], Ui), Ct))).Code.ShouldBe("card-not-found");
        b.ShouldNotBe(Guid.Empty);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EveryChange_IsAudited_WithIdsAndCounts_NeverTheTitlesOrLabels()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        var id = await CreateAsync("Secret title", Row("Secret label", groceries));
        await H.AskAsync(m => m.Send(new UpdateDashboardCard(id, "Another secret", null, ChangeOrigin.Mcp), Ct));
        await H.AskAsync(m => m.Send(new DeleteDashboardCard(id, ChangeOrigin.Mcp), Ct));

        var entries = await H.QueryAsync(db => db.AuditLog.Where(a => a.Action.StartsWith("dashboard.card.")).OrderBy(a => a.At).ToListAsync(Ct));

        entries.Select(e => e.Action).ShouldBe(["dashboard.card.created", "dashboard.card.updated", "dashboard.card.deleted"]);
        entries.ShouldAllBe(e => e.TargetId == id.ToString());
        entries.ShouldAllBe(e => !(e.Details ?? "").Contains("secret", StringComparison.OrdinalIgnoreCase));
        entries[1].Details!.ShouldContain("\"Mcp\"");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task MergingANode_MovesTheCardRowsToTheTarget()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        var restaurants = await CategoryIdAsync("restaurants.dining");
        var oldTag = await NodeAsync(TreeKind.Tag, "Viejo");
        var newTag = await NodeAsync(TreeKind.Tag, "Nuevo");
        await AddAsync(-100m, "2026-03-05", groceries);
        await CreateAsync("Food", Row("Category", groceries), Row("Tag", tag: oldTag));

        var mergedCategory = await H.AskAsync(m => m.Send(new MergeNodes(TreeKind.Category, groceries, restaurants, Ui), Ct));
        var mergedTag = await H.AskAsync(m => m.Send(new MergeNodes(TreeKind.Tag, oldTag, newTag, Ui), Ct));

        mergedCategory.IsSuccess.ShouldBeTrue(mergedCategory.Code);
        mergedTag.IsSuccess.ShouldBeTrue(mergedTag.Code);
        var rows = (await CardsAsync()).Cards.Single().Rows;
        (rows[0].CategoryId, rows[1].TagId).ShouldBe((restaurants, newTag));
        Total(rows[0]).ShouldBe(-100m); // the movement moved with its category
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnotherFamily_SeesNoCards_AndCannotChangeOrNameThisFamilysNodes()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        await AddAsync(-100m, "2026-03-05", groceries);
        var id = await CreateAsync("Mine", Row("a", groceries));
        await using var other = await ClassificationHarness.CreateAsync(Database, "Family B");
        other.Clock.Now = Today;

        var list = await other.AskAsync(m => m.Send(new GetDashboardCards(Scope("2026-03-01", "2026-03-31")), Ct));
        var update = await other.AskAsync(m => m.Send(new UpdateDashboardCard(id, "Hijacked", null, Ui), Ct));
        var delete = await other.AskAsync(m => m.Send(new DeleteDashboardCard(id, Ui), Ct));
        var reorder = await other.AskAsync(m => m.Send(new ReorderDashboardCards([id], Ui), Ct));
        var useMyCategory = await other.AskAsync(m => m.Send(new CreateDashboardCard("Theirs", [Row("a", groceries)], Ui), Ct));

        list.Value!.Cards.ShouldBeEmpty();
        update.Code.ShouldBe("card-not-found");
        delete.Code.ShouldBe("card-not-found");
        reorder.Code.ShouldBe("card-not-found");
        useMyCategory.Code.ShouldBe("node-not-found");
        (await CardsAsync()).Cards.Single().Title.ShouldBe("Mine");
    }
}

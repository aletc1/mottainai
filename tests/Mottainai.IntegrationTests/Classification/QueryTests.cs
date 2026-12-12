using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Commands.Classification;
using Mottainai.Web.Application.Commands.Transactions;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Classification;

/// <summary>The totals and the search that the dashboard and the MCP tools read: rollups, breakdowns, what is excluded, partial periods, and no leakage across families.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class QueryTests(PostgresFixture postgres) : ClassificationTestBase(postgres)
{
    private static TotalsScope Scope(TreeKind kind, Guid? node, string? from = null, string? to = null, Guid? holder = null) =>
        new(kind, node, from is null ? null : DateOnly.Parse(from, CultureInfo.InvariantCulture), to is null ? null : DateOnly.Parse(to, CultureInfo.InvariantCulture), holder, null);

    private async Task<NodeSummaryDto> SummaryAsync(TreeKind kind, Guid? node, string? from = null, string? to = null, Guid? holder = null)
    {
        var result = await H.AskAsync(m => m.Send(new GetNodeSummary(Scope(kind, node, from, to, holder)), Ct));
        result.IsSuccess.ShouldBeTrue(result.Code);

        return result.Value!;
    }

    private async Task<Guid> BookedAsync(string description, decimal amount, string date, Guid? category = null, Guid[]? tags = null, MovementType? type = null, string currency = "EUR", TransactionStatus status = TransactionStatus.Booked)
    {
        var id = await H.AddTransactionAsync(description, amount, date, currency: currency, status: status);
        if (status != TransactionStatus.Booked)
        {
            // Only booked movements are classified through the screens; a pending or cancelled one gets its category as the sync would have left it.
            await H.QueryAsync(async db =>
            {
                (await db.Transactions.SingleAsync(t => t.Id == id, Ct)).CategoryId = category;
                await db.SaveChangesAsync(Ct);

                return 0;
            });
        }
        else if (category is not null || tags is not null || type is not null)
        {
            (await ClassifyAsync(id, category: category, type: type, addTags: tags)).IsSuccess.ShouldBeTrue();
        }

        return id;
    }

    private static decimal Total(IReadOnlyList<AmountTotalDto> totals, string currency = "EUR") => totals.SingleOrDefault(t => t.Currency == currency)?.Total ?? 0m;

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ANodeTotal_IncludesItsSubtree_AndTheBreakdownSplitsItByDirectChild()
    {
        var salary = await NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var taxes = await NodeAsync(TreeKind.Category, "Housekeeping/Taxes");
        var housekeeping = (await H.QueryAsync(db => db.Categories.SingleAsync(c => c.Name == "Housekeeping", Ct))).Id;
        var deep = await NodeAsync(TreeKind.Category, "Housekeeping/Taxes/Social");
        await BookedAsync("a", -900m, "2026-01-05", salary);
        await BookedAsync("b", -250m, "2026-01-06", taxes);
        await BookedAsync("c", -50m, "2026-02-06", deep);
        await BookedAsync("d", -20m, "2026-02-07", housekeeping);
        await BookedAsync("elsewhere", -99m, "2026-02-08", await CategoryIdAsync("groceries"));

        var summary = await SummaryAsync(TreeKind.Category, housekeeping);

        Total(summary.Totals).ShouldBe(-1220m);
        summary.Totals.Single().Count.ShouldBe(4);
        Total(summary.Breakdown.Single(b => b.Name == "Salary").Totals).ShouldBe(-900m);
        Total(summary.Breakdown.Single(b => b.Name == "Taxes").Totals).ShouldBe(-300m); // its own and Social's
        var self = summary.Breakdown.Single(b => b.Role == "Self");
        (self.Path, Total(self.Totals)).ShouldBe(("Housekeeping", -20m));
        summary.ChildrenOverlap.ShouldBeFalse();
        // the breakdown always adds up to the total for a category tree
        summary.Breakdown.Sum(b => Total(b.Totals)).ShouldBe(Total(summary.Totals));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ThePeriod_LimitsTheTotal_AndTheWholeTreeReportsWhatIsUncategorised()
    {
        var groceries = await CategoryIdAsync("groceries");
        await BookedAsync("jan", -10m, "2026-01-10", groceries);
        await BookedAsync("feb", -20m, "2026-02-10", groceries);
        await BookedAsync("nothing", -5m, "2026-02-11");

        var february = await SummaryAsync(TreeKind.Category, null, "2026-02-01", "2026-02-28");
        var everything = await SummaryAsync(TreeKind.Category, null);

        Total(february.Totals).ShouldBe(-25m);
        var uncategorised = everything.Breakdown.Single(b => b.Role == "Uncategorised");
        (Total(uncategorised.Totals), uncategorised.Totals.Single().Count).ShouldBe((-5m, 1));
        Total(everything.Totals).ShouldBe(-35m);
        everything.Breakdown.Sum(b => Total(b.Totals)).ShouldBe(-35m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task InternalTransfers_AreLeftOut_UnlessTheNodeIsATransferCategory()
    {
        var transfer = await CategoryIdAsync("internal_transfer");
        var groceries = await CategoryIdAsync("groceries");
        await BookedAsync("super", -30m, "2026-03-01", groceries);
        await BookedAsync("to savings", -500m, "2026-03-02", transfer, type: MovementType.InternalTransfer);
        await BookedAsync("odd", -7m, "2026-03-03", groceries, type: MovementType.InternalTransfer);

        Total((await SummaryAsync(TreeKind.Category, null)).Totals).ShouldBe(-30m);
        Total((await SummaryAsync(TreeKind.Category, groceries)).Totals).ShouldBe(-30m);
        Total((await SummaryAsync(TreeKind.Category, transfer)).Totals).ShouldBe(-500m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARefund_NetsAgainstItsCategory()
    {
        var groceries = await CategoryIdAsync("groceries");
        await BookedAsync("super", -80m, "2026-03-01", groceries);
        await BookedAsync("devolucion", 15m, "2026-03-04", groceries, type: MovementType.Refund);

        Total((await SummaryAsync(TreeKind.Category, groceries)).Totals).ShouldBe(-65m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task PendingMovements_AreASeparateSubtotal_NeverAddedToTheTotal()
    {
        var groceries = await CategoryIdAsync("groceries");
        await BookedAsync("booked", -40m, "2026-03-01", groceries);
        await BookedAsync("pending", -9m, "2026-03-02", groceries, status: TransactionStatus.Pending);
        await BookedAsync("gone", -1000m, "2026-03-02", groceries, status: TransactionStatus.Cancelled);

        var summary = await SummaryAsync(TreeKind.Category, groceries);

        Total(summary.Totals).ShouldBe(-40m);
        (Total(summary.Pending), summary.Pending.Single().Count).ShouldBe((-9m, 1));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task CurrenciesAreNeverAddedTogether()
    {
        var groceries = await CategoryIdAsync("groceries");
        await BookedAsync("eur", -40m, "2026-03-01", groceries);
        await BookedAsync("dkk", -300m, "2026-03-02", groceries, currency: "DKK");

        var summary = await SummaryAsync(TreeKind.Category, groceries);

        summary.Totals.Select(t => (t.Currency, t.Total)).OrderBy(t => t.Currency).ShouldBe([("DKK", -300m), ("EUR", -40m)]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ATagNode_CountsAMovementOnce_AndSaysWhenItsChildrenOverlap()
    {
        var social = await NodeAsync(TreeKind.Tag, "Taxes/Social");
        var yearly = await NodeAsync(TreeKind.Tag, "Taxes/Yearly");
        var taxes = (await H.QueryAsync(db => db.Tags.SingleAsync(t => t.Name == "Taxes", Ct))).Id;
        await BookedAsync("both", -100m, "2026-03-01", tags: [social, yearly]);
        await BookedAsync("one", -50m, "2026-03-02", tags: [social]);
        await BookedAsync("none", -7m, "2026-03-03");

        var summary = await SummaryAsync(TreeKind.Tag, taxes);

        (Total(summary.Totals), summary.Totals.Single().Count).ShouldBe((-150m, 2));
        Total(summary.Breakdown.Single(b => b.Name == "Social").Totals).ShouldBe(-150m);
        Total(summary.Breakdown.Single(b => b.Name == "Yearly").Totals).ShouldBe(-100m);
        summary.ChildrenOverlap.ShouldBeTrue();
        summary.OverlapCount.ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ThePersonsShare_WeighsTheirAmounts()
    {
        var groceries = await CategoryIdAsync("groceries");
        await BookedAsync("shared", -100m, "2026-03-01", groceries);
        await H.QueryAsync(async db =>
        {
            var holder = await db.BankAccountHolders.SingleAsync(Ct);
            holder.Share = 0.4m;
            await db.SaveChangesAsync(Ct);

            return 0;
        });

        Total((await SummaryAsync(TreeKind.Category, groceries, holder: H.UserId)).Totals).ShouldBe(-40m);
        Total((await SummaryAsync(TreeKind.Category, groceries, holder: Guid.NewGuid())).Totals).ShouldBe(0m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheEvolution_SplitsByYear_AndFlagsThePartialOnes()
    {
        H.Clock.Now = new DateTimeOffset(2026, 6, 15, 0, 0, 0, TimeSpan.Zero);
        var salary = await NodeAsync(TreeKind.Category, "Housekeeping/Salary");
        var taxes = await NodeAsync(TreeKind.Category, "Housekeeping/Taxes");
        var housekeeping = (await H.QueryAsync(db => db.Categories.SingleAsync(c => c.Name == "Housekeeping", Ct))).Id;
        await BookedAsync("a", -900m, "2024-11-05", salary);
        await BookedAsync("b", -250m, "2025-03-06", taxes);
        await BookedAsync("c", -900m, "2025-03-06", salary);
        await BookedAsync("d", -50m, "2026-02-06", taxes);

        var result = await H.AskAsync(m => m.Send(new GetNodeEvolution(Scope(TreeKind.Category, housekeeping), "year", true), Ct));

        result.IsSuccess.ShouldBeTrue(result.Code);
        var buckets = result.Value!.Buckets;
        buckets.Select(b => b.Period).ShouldBe(["2024", "2025", "2026"]);
        buckets.Select(b => b.Partial).ShouldBe([true, false, true]); // history starts in Nov 2024; 2026 is still running
        buckets.Select(b => Total(b.Totals)).ShouldBe([-900m, -1150m, -50m]);
        var y2025 = buckets[1];
        Total(y2025.Breakdown.Single(b => b.Name == "Salary").Totals).ShouldBe(-900m);
        Total(y2025.Breakdown.Single(b => b.Name == "Taxes").Totals).ShouldBe(-250m);
        y2025.Breakdown.Sum(b => Total(b.Totals)).ShouldBe(Total(y2025.Totals));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ByMonth_EmptyMonthsAppearWithZero_AndARangeThatCutsAMonthMakesItPartial()
    {
        H.Clock.Now = new DateTimeOffset(2026, 6, 15, 0, 0, 0, TimeSpan.Zero);
        var groceries = await CategoryIdAsync("groceries");
        await BookedAsync("jan", -10m, "2026-01-01", groceries);
        await BookedAsync("mar", -30m, "2026-03-31", groceries);

        var whole = (await H.AskAsync(m => m.Send(new GetNodeEvolution(Scope(TreeKind.Category, groceries, "2026-01-01", "2026-03-31"), null, false), Ct))).Value!;
        var cut = (await H.AskAsync(m => m.Send(new GetNodeEvolution(Scope(TreeKind.Category, groceries, "2026-01-15", "2026-03-31"), "month", false), Ct))).Value!;

        whole.Buckets.Select(b => (b.Period, Total(b.Totals))).ShouldBe([("2026-01", -10m), ("2026-02", 0m), ("2026-03", -30m)]);
        whole.Buckets.Select(b => b.Partial).ShouldBe([false, false, false]); // the history starts on Jan 1 and the range ends on Mar 31: all three are covered
        cut.Buckets[0].Partial.ShouldBeTrue();
        cut.Buckets[1].Partial.ShouldBeFalse();
        (await H.AskAsync(m => m.Send(new GetNodeEvolution(Scope(TreeKind.Category, groceries), "week", false), Ct))).Code.ShouldBe("invalid-granularity");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnotherFamilysNode_IsNotFound_AndItsMovementsNeverAddUp()
    {
        var groceries = await CategoryIdAsync("groceries");
        await BookedAsync("mine", -40m, "2026-03-01", groceries);
        var b = await ClassificationHarness.CreateAsync(Database, "Family B");
        await b.AddTransactionAsync("theirs", -1000m, "2026-03-01");

        (await b.AskAsync(m => m.Send(new GetNodeSummary(Scope(TreeKind.Category, groceries)), Ct))).Code.ShouldBe("node-not-found");
        (await b.AskAsync(m => m.Send(new GetNodeEvolution(Scope(TreeKind.Category, groceries), "year", true), Ct))).Code.ShouldBe("node-not-found");
        Total((await b.AskAsync(m => m.Send(new GetNodeSummary(Scope(TreeKind.Category, null)), Ct))).Value!.Totals).ShouldBe(-1000m);
        Total((await SummaryAsync(TreeKind.Category, null)).Totals).ShouldBe(-40m);
        await b.DisposeAsync();
    }

    private async Task<TransactionPageDto> ListAsync(ListTransactions request)
    {
        var result = await H.AskAsync(m => m.Send(request, Ct));
        result.IsSuccess.ShouldBeTrue(result.Code);

        return result.Value!;
    }

    private static ListTransactions Query(Guid? category = null, bool uncategorised = false, Guid? tag = null, decimal? min = null, decimal? max = null, string? sign = null, string? type = null, string? sort = null, bool ascending = false, string? search = null) =>
        new(null, null, null, null, search, null, 1, 50, null, category, uncategorised, tag, min, max, sign, type, sort, ascending);

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSearch_FiltersByCategoryNodeWithDescendants_Tag_Uncategorised_Amount_Sign_AndType()
    {
        var taxes = await NodeAsync(TreeKind.Category, "Housekeeping/Taxes");
        var social = await NodeAsync(TreeKind.Category, "Housekeeping/Taxes/Social");
        var housekeeping = (await H.QueryAsync(db => db.Categories.SingleAsync(c => c.Name == "Housekeeping", Ct))).Id;
        var tag = await NodeAsync(TreeKind.Tag, "Yearly");
        var a = await BookedAsync("tgss", -250m, "2026-03-01", social, tags: [tag]);
        var b = await BookedAsync("aeat", -90m, "2026-03-02", taxes);
        var c = await BookedAsync("cine", -12m, "2026-03-03");
        var d = await BookedAsync("nomina", 1800m, "2026-03-04", await CategoryIdAsync("income.salary"), type: MovementType.Income);

        (await ListAsync(Query(category: housekeeping))).Items.Select(i => i.Id).Order().ShouldBe(new[] { a, b }.Order());
        (await ListAsync(Query(category: taxes))).Total.ShouldBe(2);
        (await ListAsync(Query(tag: tag))).Items.Single().Id.ShouldBe(a);
        (await ListAsync(Query(uncategorised: true))).Items.Single().Id.ShouldBe(c);
        (await ListAsync(Query(min: -100m, max: -10m))).Items.Select(i => i.Id).Order().ShouldBe(new[] { b, c }.Order());
        (await ListAsync(Query(sign: "credit"))).Items.Single().Id.ShouldBe(d);
        (await ListAsync(Query(type: "Income"))).Items.Single().Id.ShouldBe(d);
        (await ListAsync(Query(search: "TGSS"))).Items.Single().Id.ShouldBe(a);

        var byAmount = await ListAsync(Query(sort: "amount", ascending: true));
        byAmount.Items.Select(i => i.Amount).ShouldBe([-250m, -90m, -12m, 1800m]);
        var first = byAmount.Items[0];
        (first.CategoryPath, first.Tags.Single().Path, first.ClassificationSource, first.ManualLocked).ShouldBe(("Housekeeping/Taxes/Social", "Yearly", "Manual", true));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSearch_RejectsABadFilter_AndAnUnknownNode()
    {
        (await H.AskAsync(m => m.Send(Query(sign: "sideways"), Ct))).Code.ShouldBe("invalid-filter");
        (await H.AskAsync(m => m.Send(Query(type: "Nonsense"), Ct))).Code.ShouldBe("invalid-movement-type");
        (await H.AskAsync(m => m.Send(Query(sort: "colour"), Ct))).Code.ShouldBe("invalid-sort");
        (await H.AskAsync(m => m.Send(Query(category: Guid.NewGuid()), Ct))).Code.ShouldBe("node-not-found");
        (await H.AskAsync(m => m.Send(Query(category: Guid.NewGuid(), uncategorised: true), Ct))).Code.ShouldBe("invalid-filter");
    }
}

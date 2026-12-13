using Mottainai.IntegrationTests.Classification;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Dashboard;
using Mottainai.Web.Application.Dashboard;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Dashboard;

/// <summary>The period's biggest movements: by size whatever the sign, without internal transfers, one list per currency.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class BiggestMovementsTests(PostgresFixture postgres) : DashboardTestBase(postgres)
{
    private async Task<BiggestMovementsDto> BiggestAsync(DashboardScope? scope = null)
    {
        var result = await H.AskAsync(m => m.Send(new GetBiggestMovements(scope ?? Scope("2026-03-01", "2026-03-31")), Ct));
        result.IsSuccess.ShouldBeTrue(result.Code);

        return result.Value!;
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheBiggest_AreBySize_EitherSign_AndLeaveOutInternalTransfers_AndOtherPeriods()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        await AddAsync(-50m, "2026-03-02", groceries);
        await AddAsync(3000m, "2026-03-03", await CategoryIdAsync("income.salary"));
        await AddAsync(-4000m, "2026-03-04", await CategoryIdAsync("savings_investments.investments"));
        await AddAsync(-9000m, "2026-03-05", await CategoryIdAsync("internal_transfer"), MovementType.InternalTransfer);
        await AddAsync(-8000m, "2026-02-28", groceries);
        await AddAsync(-70m, "2026-03-06", groceries, status: TransactionStatus.Pending);
        await AddAsync(-10m, "2026-03-07"); // uncategorised

        var items = (await BiggestAsync()).Currencies.Single().Items;

        items.Select(i => i.Amount).ShouldBe([-4000m, 3000m, -50m, -10m]);
        items.Select(i => i.CategoryKind).ShouldBe(["Saving", "Income", "Expense", "Uncategorised"]);
        items[^1].CategoryId.ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task OnlyTheTenBiggest_PerCurrency_AreListed_WithTheirTags()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        var tag = await NodeAsync(TreeKind.Tag, "Vivienda vacacional");
        Guid biggest = Guid.Empty;
        for (var i = 1; i <= 12; i++)
        {
            var id = await AddAsync(-i * 10m, $"2026-03-{i:00}", groceries);
            if (i == 12)
            {
                biggest = id;
            }
        }

        await AddAsync(-1m, "2026-03-20", groceries, currency: "DKK");
        await H.QueryAsync(async db =>
        {
            db.TransactionTags.Add(new TransactionTag { TransactionId = biggest, TagId = tag, Source = TagSource.Manual });
            await db.SaveChangesAsync(Ct);

            return true;
        });

        var result = await BiggestAsync();

        result.Currencies.Select(c => c.Currency).ShouldBe(["DKK", "EUR"]);
        var eur = result.Currencies.Single(c => c.Currency == "EUR").Items;
        eur.Count.ShouldBe(10);
        eur[0].Amount.ShouldBe(-120m);
        eur[0].Tags.ShouldBe(["Vivienda vacacional"]);
        eur.Select(i => i.Amount).ShouldNotContain(-10m); // the two smallest are left out
        eur.Select(i => i.Amount).ShouldNotContain(-20m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnotherFamily_SeesNone_AndAnInvalidPeriodIsRefused()
    {
        await AddAsync(-123m, "2026-03-05", await CategoryIdAsync("groceries.supermarket"));
        await using var other = await ClassificationHarness.CreateAsync(Database, "Family B");
        other.Clock.Now = Today;

        var theirs = await other.AskAsync(m => m.Send(new GetBiggestMovements(Scope("2026-03-01", "2026-03-31")), Ct));
        var invalid = await H.AskAsync(m => m.Send(new GetBiggestMovements(Scope("2026-03-31", "2026-03-01")), Ct));

        theirs.Value!.Currencies.ShouldBeEmpty();
        invalid.Code.ShouldBe("invalid-filter");
    }
}

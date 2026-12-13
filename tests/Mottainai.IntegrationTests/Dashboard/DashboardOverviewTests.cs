using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Common;
using Mottainai.Web.Application.Commands.Dashboard;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Dashboard;

/// <summary>The metric rules of docs/dashboard.md, as the home page's one answer.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class DashboardOverviewTests(PostgresFixture postgres) : DashboardTestBase(postgres)
{
    [Fact]
    [Trait("Category", "Integration")]
    public async Task Income_Spending_AndSavings_FollowTheCategory_AndTransfersAndPendingStayOut()
    {
        var salary = await CategoryIdAsync("income.salary");
        var groceries = await CategoryIdAsync("groceries.supermarket");
        var savings = await CategoryIdAsync("savings_investments.savings");
        var transfer = await CategoryIdAsync("internal_transfer");
        await AddAsync(3000m, "2026-03-01", salary);
        await AddAsync(100m, "2026-03-02"); // uncategorised credit: income
        await AddAsync(-200m, "2026-03-03", groceries);
        await AddAsync(50m, "2026-03-04", groceries, MovementType.Refund); // a refund in its category nets against it
        await AddAsync(-40m, "2026-03-05"); // uncategorised debit: spending
        await AddAsync(-500m, "2026-03-06", savings, MovementType.Saving);
        await AddAsync(-300m, "2026-03-07", transfer, MovementType.InternalTransfer);
        await AddAsync(-77m, "2026-03-08", groceries, MovementType.InternalTransfer); // an internal transfer by type is out whatever its category says
        await AddAsync(-25m, "2026-03-09", groceries, status: TransactionStatus.Pending);
        await AddAsync(-999m, "2026-03-10", groceries, status: TransactionStatus.Superseded);
        await AddAsync(-888m, "2026-03-10", groceries, status: TransactionStatus.Cancelled);

        var overview = Eur(await OverviewAsync());

        overview.Period.Income.ShouldBe(3100m);
        overview.Period.Spending.ShouldBe(190m); // 200 - 50 + 40
        overview.Period.ToSavings.ShouldBe(500m);
        overview.Period.Net.ShouldBe(2910m); // savings are neither income nor spending
        overview.Period.SavingsRate.ShouldBe(0.9387m);
        overview.Period.UncategorisedSpending.ShouldBe(40m);
        overview.Period.Count.ShouldBe(6); // transfers, pending, superseded and cancelled are not counted
        overview.Pending.ShouldBe(new PendingDto(1, -25m));
        overview.Nature.Essential.ShouldBe(150m); // groceries are essential, net of the refund
        overview.Nature.Unassigned.ShouldBe(40m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSavingsRate_IsNull_WhenNothingCameIn()
    {
        await AddAsync(-10m, "2026-03-03", await CategoryIdAsync("groceries.supermarket"));

        var overview = Eur(await OverviewAsync());

        overview.Period.Income.ShouldBe(0m);
        overview.Period.SavingsRate.ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EveryCurrency_HasItsOwnBlock_NeverAddedToTheOthers()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        await AddAsync(-10m, "2026-03-03", groceries);
        await AddAsync(-700m, "2026-03-04", groceries, currency: "DKK");

        var overview = await OverviewAsync();

        overview.Currencies.Select(c => c.Currency).ShouldBe(["DKK", "EUR"]);
        overview.Currencies.Single(c => c.Currency == "DKK").Period.Spending.ShouldBe(700m);
        Eur(overview).Period.Spending.ShouldBe(10m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ARunningMonth_IsComparedToTheSameDaysLastYear_AndToTheAverageOfTheFullMonthsBefore()
    {
        var salary = await CategoryIdAsync("income.salary");
        var groceries = await CategoryIdAsync("groceries.supermarket");
        // Fourteen full months of history: 1,000 in and 100 out on the 5th of each, from January 2025 to February 2026.
        for (var month = new DateOnly(2025, 1, 5); month <= new DateOnly(2026, 2, 5); month = month.AddMonths(1))
        {
            await AddAsync(1000m, Iso(month), salary);
            await AddAsync(-100m, Iso(month), groceries);
        }

        await AddAsync(-60m, "2026-03-05", groceries);
        await AddAsync(-500m, "2025-03-20", groceries); // last March, after the 15th: not part of the same days

        var result = await OverviewAsync();
        var overview = Eur(result);

        result.InProgress.ShouldBeTrue();
        result.HistoryStart.ShouldBe(D("2025-01-05"));
        overview.Period.Spending.ShouldBe(60m);
        overview.LastYear.ShouldNotBeNull();
        (overview.LastYear.From, overview.LastYear.To).ShouldBe((D("2025-03-01"), D("2025-03-15")));
        overview.LastYear.Value.Spending.ShouldBe(100m);
        overview.LastYear.Partial.ShouldBeFalse();
        overview.Average.ShouldNotBeNull();
        overview.Average.MonthsUsed.ShouldBe(12);
        overview.Average.Value.Spending.ShouldBe(141.67m, 0.01m); // (11 x 100 + 100 + 500) / 12: March 2025 is one of the twelve
        overview.Average.Value.Income.ShouldBe(1000m);
        // Fifteen of March's thirty-one days have gone by, so the figures to read the to-date ones against are 15/31 of the usual.
        overview.Average.ToDate.ShouldNotBeNull();
        overview.Average.ToDate.Spending.ShouldBe(141.67m * 15m / 31m, 0.01m);
        overview.Average.ToDate.Income.ShouldBe(1000m * 15m / 31m, 0.01m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFinishedPeriod_HasNoUsualToDate()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        await AddAsync(-100m, "2026-01-01", groceries); // the history starts on the 1st, so January is a full month
        await AddAsync(-100m, "2026-02-05", groceries);

        var overview = Eur(await OverviewAsync(Scope("2026-02-01", "2026-02-28")));

        overview.Average.ShouldNotBeNull();
        overview.Average.ToDate.ShouldBeNull();
        overview.TopCategories.ShouldAllBe(t => t.AverageToDate == null);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AShortHistory_HasNoLastYear_AndAnAverageOfTheFullMonthsThereAre()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        await AddAsync(-10m, "2025-12-20", groceries); // a partial month: the history starts inside it
        await AddAsync(-100m, "2026-01-05", groceries);
        await AddAsync(-300m, "2026-02-05", groceries);
        await AddAsync(-60m, "2026-03-05", groceries);

        var overview = Eur(await OverviewAsync());

        overview.LastYear.ShouldBeNull();
        overview.Average.ShouldNotBeNull();
        overview.Average.MonthsUsed.ShouldBe(2); // January and February: December is not fully covered
        overview.Average.Value.Spending.ShouldBe(200m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheAverage_IsScaledToTheLengthOfThePeriod()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        for (var month = new DateOnly(2025, 1, 5); month <= new DateOnly(2025, 12, 5); month = month.AddMonths(1))
        {
            await AddAsync(-100m, Iso(month), groceries);
        }

        var year = Eur(await OverviewAsync(Scope("2026-01-01", "2026-12-31")));
        var quarter = Eur(await OverviewAsync(Scope("2026-01-01", "2026-03-31")));

        year.Average!.Value.Spending.ShouldBe(1200m); // twelve months of 100
        quarter.Average!.Value.Spending.ShouldBe(300m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSeries_HasTwelveMonthsEndingWithThePeriod_AndFlagsThePartialOnes()
    {
        var salary = await CategoryIdAsync("income.salary");
        var groceries = await CategoryIdAsync("groceries.supermarket");
        await AddAsync(1000m, "2025-12-01", salary);
        await AddAsync(-400m, "2025-12-06", groceries);
        await AddAsync(-60m, "2026-03-05", groceries);

        var series = Eur(await OverviewAsync()).Series;

        series.Count.ShouldBe(12);
        series[0].Month.ShouldBe("2025-04");
        series[^1].Month.ShouldBe("2026-03");
        series[^1].Partial.ShouldBeTrue(); // still running
        series[0].Partial.ShouldBeTrue(); // before the history starts
        var december = series.Single(p => p.Month == "2025-12");
        (december.Income, december.Spending, december.Net).ShouldBe((1000m, 400m, 600m));
        december.Partial.ShouldBeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheTopCategories_AreTheTopLevelOnes_WithWhatIsUsual_AndTheUncategorisedPartIsOne()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        var restaurants = await CategoryIdAsync("restaurants.dining");
        var uncategorisedNode = await CategoryIdAsync("uncategorised");
        await AddAsync(-100m, "2026-02-01", groceries);
        await AddAsync(-300m, "2026-03-05", groceries);
        await AddAsync(-50m, "2026-03-06", groceries);
        await AddAsync(-80m, "2026-03-07", restaurants);
        await AddAsync(-20m, "2026-03-08"); // no category at all
        await AddAsync(-10m, "2026-03-09", uncategorisedNode); // the family's "uncategorised" node

        var top = Eur(await OverviewAsync()).TopCategories;

        top.Select(t => (t.Name, t.Spending)).ShouldBe([("Alimentación", 350m), ("Restaurantes", 80m), ("Sin categorizar", 30m)]);
        top[0].Average.ShouldBe(100m); // February is the only full month with history
        top[0].AverageToDate.ShouldBe(Math.Round(100m * 15m / 31m, 2));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheTopIncome_IsBySourceCategory_NotRolledUpToItsRoot_WithUncategorisedCreditsAsOnePart()
    {
        var salary = await CategoryIdAsync("income.salary");
        var otherIncome = await CategoryIdAsync("income.other_income");
        await AddAsync(1000m, "2026-01-01", salary); // the history starts on the 1st, so January is a full month
        await AddAsync(1000m, "2026-02-05", salary);
        await AddAsync(200m, "2026-02-06", otherIncome);
        await AddAsync(3000m, "2026-03-05", salary);
        await AddAsync(400m, "2026-03-06", otherIncome);
        await AddAsync(25m, "2026-03-07"); // an uncategorised credit
        await AddAsync(-60m, "2026-03-08"); // an uncategorised debit is not income
        await AddAsync(-10m, "2026-03-09", await CategoryIdAsync("groceries.supermarket"));

        var overview = Eur(await OverviewAsync());

        overview.TopIncome.Select(t => (t.Name, t.Income)).ShouldBe([("Nómina", 3000m), ("Otros ingresos", 400m), ("", 25m)]);
        overview.TopIncome[0].Average.ShouldBe(1000m); // January and February are the full months before March
        overview.TopIncome[1].Average.ShouldBe(100m);
        overview.TopIncome[0].AverageToDate.ShouldBe(Math.Round(1000m * 15m / 31m, 2));
        overview.TopIncome[2].NodeId.ShouldBeNull();
        overview.TopIncome.Sum(t => t.Income).ShouldBe(overview.Period.Income); // the parts add up to the card's income
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Coverage_SaysWhereEachAccountsHistoryStartsAndEnds_AndListsAnAccountWithNone()
    {
        var groceries = await CategoryIdAsync("groceries.supermarket");
        var second = await H.AddAccountAsync();
        await AddAsync(-10m, "2025-12-05", groceries);
        await AddAsync(-10m, "2026-03-05", groceries);
        await AddAsync(-10m, "2026-02-01", groceries, account: second);
        await AddAsync(-10m, "2026-03-09", groceries, status: TransactionStatus.Pending, account: second); // pending: not part of the history
        var (_, empty) = await AddMemberWithJointAccountAsync();

        var coverage = (await OverviewAsync()).Coverage;

        coverage.Count.ShouldBe(3);
        var first = coverage.Single(c => c.AccountId == H.AccountId);
        (first.First, first.Last).ShouldBe((D("2025-12-05"), D("2026-03-05")));
        var other = coverage.Single(c => c.AccountId == second);
        (other.First, other.Last).ShouldBe((D("2026-02-01"), D("2026-02-01")));
        var none = coverage.Single(c => c.AccountId == empty);
        (none.First, none.Last).ShouldBe((null, null));
        coverage[^1].AccountId.ShouldBe(empty); // an account with no history is last
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnInvalidPeriod_IsRefused()
    {
        var backwards = await H.AskAsync(m => m.Send(new GetDashboardOverview(Scope("2026-03-31", "2026-03-01")), Ct));
        var open = await H.AskAsync(m => m.Send(new GetDashboardOverview(Scope("2026-03-01")), Ct));
        var tooLong = await H.AskAsync(m => m.Send(new GetDashboardOverview(Scope("2000-01-01", "2026-03-01")), Ct));
        var both = await H.AskAsync(m => m.Send(new GetDashboardOverview(Scope("2026-03-01", "2026-03-31", Guid.NewGuid(), joint: true)), Ct));

        foreach (var result in new[] { backwards, open, tooLong, both })
        {
            (result.Kind, result.Code).ShouldBe((ErrorKind.Invalid, "invalid-filter"));
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task WithoutAPeriod_TheCurrentMonthIsUsed()
    {
        await AddAsync(-60m, "2026-03-05", await CategoryIdAsync("groceries.supermarket"));

        var result = await OverviewAsync(Scope());

        (result.From, result.To).ShouldBe((D("2026-03-01"), D("2026-03-31")));
        Eur(result).Period.Spending.ShouldBe(60m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AFamilyWithNoMovements_GetsAnEmptyAnswer()
    {
        var result = await OverviewAsync();

        result.Currencies.ShouldBeEmpty();
        result.HistoryStart.ShouldBeNull();
    }
}

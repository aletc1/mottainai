using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Classification;
using Mottainai.Web.Application.Commands.Classification;
using Mottainai.Web.Application.Commands.Transactions;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Dashboard;

/// <summary>"Me", "my wife" and "joint": a person sees their share of each account (so the people add up to the family), joint sees the shared accounts in full.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class DashboardHolderTests(PostgresFixture postgres) : DashboardTestBase(postgres)
{
    private async Task<Guid> GroceriesAsync() => await CategoryIdAsync("groceries.supermarket");

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APersonSeesTheirShare_AndThePeopleAddUpToTheFamily()
    {
        var (member, joint) = await AddMemberWithJointAccountAsync();
        var groceries = await GroceriesAsync();
        await AddAsync(-100m, "2026-03-05", groceries); // the owner's own account
        await AddAsync(-200m, "2026-03-06", groceries, account: joint); // joint, half each

        var family = Eur(await OverviewAsync(Scope("2026-03-01", "2026-03-31"))).Period.Spending;
        var owner = Eur(await OverviewAsync(Scope("2026-03-01", "2026-03-31", H.UserId))).Period.Spending;
        var other = Eur(await OverviewAsync(Scope("2026-03-01", "2026-03-31", member))).Period.Spending;

        (family, owner, other).ShouldBe((300m, 200m, 100m));
        (owner + other).ShouldBe(family);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Joint_KeepsTheSharedAccountsInFull()
    {
        var (_, joint) = await AddMemberWithJointAccountAsync();
        var groceries = await GroceriesAsync();
        await AddAsync(-100m, "2026-03-05", groceries);
        await AddAsync(-200m, "2026-03-06", groceries, account: joint);

        var overview = Eur(await OverviewAsync(Scope("2026-03-01", "2026-03-31", joint: true)));
        var breakdown = (await BreakdownAsync(Scope("2026-03-01", "2026-03-31", joint: true))).Currencies.Single();

        overview.Period.Spending.ShouldBe(200m);
        breakdown.Totals.Spending.ShouldBe(200m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Coverage_FollowsTheHolder_AndJoint()
    {
        var (member, joint) = await AddMemberWithJointAccountAsync();
        await AddAsync(-100m, "2026-03-05", await GroceriesAsync());
        await AddAsync(-200m, "2026-03-06", await GroceriesAsync(), account: joint);

        var everyone = (await OverviewAsync(Scope("2026-03-01", "2026-03-31"))).Coverage.Select(c => c.AccountId);
        var onlyJoint = (await OverviewAsync(Scope("2026-03-01", "2026-03-31", joint: true))).Coverage.Select(c => c.AccountId);
        var theMember = (await OverviewAsync(Scope("2026-03-01", "2026-03-31", member))).Coverage.Select(c => c.AccountId);

        everyone.Order().ShouldBe(new[] { H.AccountId, joint }.Order());
        onlyJoint.ShouldBe([joint]);
        theMember.ShouldBe([joint]); // the member holds only the shared account
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSameFlagFiltersTheTotalsOfAnodeAndTheMovementList()
    {
        var (_, joint) = await AddMemberWithJointAccountAsync();
        var groceries = await GroceriesAsync();
        await AddAsync(-100m, "2026-03-05", groceries);
        var jointMovement = await AddAsync(-200m, "2026-03-06", groceries, account: joint);

        var summary = await H.AskAsync(m => m.Send(new GetNodeSummary(new TotalsScope(TreeKind.Category, groceries, null, null, null, null) { JointOnly = true }), Ct));
        var list = await H.AskAsync(m => m.Send(new ListTransactions(null, null, null, null, null, null, 1, 50) { Joint = true }, Ct));

        summary.Value!.Totals.Single().Total.ShouldBe(-200m);
        list.Value!.Items.Select(t => t.Id).ShouldBe([jointMovement]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task APersonAndJoint_AreNeverCombined_AnywhereTheyCanBeAsked()
    {
        var groceries = await GroceriesAsync();
        var both = new TotalsScope(TreeKind.Category, groceries, null, null, H.UserId, null) { JointOnly = true };

        var summary = await H.AskAsync(m => m.Send(new GetNodeSummary(both), Ct));
        var evolution = await H.AskAsync(m => m.Send(new GetNodeEvolution(both, "year", false), Ct));
        var list = await H.AskAsync(m => m.Send(new ListTransactions(null, H.UserId, null, null, null, null, 1, 50) { Joint = true }, Ct));

        foreach (var code in new[] { summary.Code, evolution.Code, list.Code })
        {
            code.ShouldBe("invalid-filter");
        }
    }
}

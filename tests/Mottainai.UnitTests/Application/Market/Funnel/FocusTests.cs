using Mottainai.Web.Application.Market.Funnel;
using Mottainai.Web.Domain.Market;

namespace Mottainai.UnitTests.Application.Market.Funnel;

public class FocusTests
{
    private static readonly FunnelParameters Small = new() { FocusSize = 3, MaxPerSectorGlobal = 0 };

    private static FocusScope Scope(string text) => FocusScope.TryParse(text, out var scope) ? scope : throw new InvalidOperationException(text);

    private static FocusCompany Scored(string key, int rank, string sector = "technology", HomeRegion region = HomeRegion.US, string? industry = null) =>
        new(Guid.CreateVersion7(), key, region, sector, industry, rank, 5, null, null);

    private static FocusCompany Dropped(string key, FunnelReason reason, string rule, int stage = 2) =>
        new(Guid.CreateVersion7(), key, HomeRegion.US, "technology", null, null, stage, reason, rule);

    // ---- scopes

    [Theory]
    [InlineData("global", true, "global")]
    [InlineData("region:Europe", true, "region:Europe")]
    [InlineData("sector:technology", true, "sector:technology")]
    [InlineData("industry:software", true, "industry:software")]
    [InlineData("region:US,sector:health", true, "region:US,sector:health")]
    [InlineData("sector:health,region:US", true, "region:US,sector:health")]
    [InlineData("region:US,industry:software", true, "region:US,industry:software")]
    [InlineData("index:ibex35", true, "index:ibex35")]
    [InlineData("region:Mars", false, null)]
    [InlineData("sector:nonsense", false, null)]
    [InlineData("industry:nonsense", false, null)]
    [InlineData("sector:technology,industry:software", false, null)]
    [InlineData("index:ibex35,region:US", false, null)]
    [InlineData("index:../etc", false, null)]
    [InlineData("region:US,region:Europe", false, null)]
    [InlineData("region:europe", false, null)]
    [InlineData("", false, null)]
    [InlineData(null, false, null)]
    public void AScopeIsParsedAndChecked(string? text, bool valid, string? canonical)
    {
        FocusScope.TryParse(text, out var scope).ShouldBe(valid);
        if (valid)
        {
            scope.Text.ShouldBe(canonical);
        }
    }

    [Fact]
    public void OnlyTheGlobalAndTheRegionalListsAreStored()
    {
        var global = Scope("global");
        var region = Scope("region:US");
        var combined = Scope("region:US,sector:health");
        var sector = Scope("sector:health");

        (global.IsStored, region.IsStored, combined.IsStored, sector.IsStored).ShouldBe((true, true, false, false));
    }

    // ---- lists

    [Fact]
    public void TheListKeepsTheGlobalOrder_AndNumbersAgainInTheScope()
    {
        var companies = new[] { Scored("a", 1, region: HomeRegion.Europe), Scored("b", 2), Scored("c", 3, region: HomeRegion.Europe), Scored("d", 4), Dropped("x", FunnelReason.Filter, "fcf-positive") };

        var europe = Scope("region:Europe");
        var list = FocusLists.Build(companies, europe, Small);

        list.Items.Select(i => (i.ScopeRank, i.GlobalRank)).ShouldBe([(1, 1), (2, 3)]);
    }

    [Fact]
    public void AListHoldsAtMostTheFocusSize()
    {
        var companies = Enumerable.Range(1, 10).Select(i => Scored($"c{i}", i)).ToList();

        FocusLists.Build(companies, FocusScope.ForGlobal, Small).Items.Count.ShouldBe(3);
    }

    [Fact]
    public void TheGlobalListCapsTheCompaniesOfASector_ButOtherListsDoNot()
    {
        // Rank 1 to 6 are technology, 7 and 8 health: with a cap of two the global list is two technology, then the health ones.
        var companies = Enumerable.Range(1, 6).Select(i => Scored($"t{i}", i)).Concat([Scored("h1", 7, "health"), Scored("h2", 8, "health")]).ToList();
        var capped = new FunnelParameters { FocusSize = 4, MaxPerSectorGlobal = 2 };

        FocusLists.Build(companies, FocusScope.ForGlobal, capped).Items.Select(i => i.GlobalRank).ShouldBe([1, 2, 7, 8]);

        var technology = Scope("sector:technology");
        FocusLists.Build(companies, technology, capped).Items.Select(i => i.GlobalRank).ShouldBe([1, 2, 3, 4]);
    }

    [Fact]
    public void AnIndexListHasOnlyItsMembers_AndAnEmptyOneWithoutMemberships()
    {
        var a = Scored("a", 1);
        var b = Scored("b", 2);
        var index = Scope("index:ibex35");

        FocusLists.Build([a, b], index, Small, new HashSet<Guid> { b.InstrumentId }).Items.Select(i => i.InstrumentId).ShouldBe([b.InstrumentId]);
        FocusLists.Build([a, b], index, Small).Items.ShouldBeEmpty();
    }

    // ---- movements

    private static Dictionary<Guid, FocusCompany> ById(params FocusCompany[] companies) => companies.ToDictionary(c => c.InstrumentId);

    [Fact]
    public void TheFirstRun_IsAllEntries()
    {
        var a = Scored("a", 1);
        var b = Scored("b", 2);

        var moves = FocusMovements.Compare(null, FocusLists.Build([a, b], FocusScope.ForGlobal, Small), ById(a, b), false, Small);

        moves.Select(m => (m.Change, m.NewRank, m.Reason)).ShouldBe([(FocusChange.Entered, 1, FocusReason.Score), (FocusChange.Entered, 2, FocusReason.Score)]);
    }

    [Fact]
    public void ACompanyThatMovesEntersOrExits_ShowsFromAndTo()
    {
        var a = Scored("a", 1);
        var b = Scored("b", 2);
        var c = Scored("c", 3);
        var d = Scored("d", 4);
        var before = FocusLists.Build([a, b, c, d], FocusScope.ForGlobal, Small); // a b c

        // Next week: b leads, a falls to the third place, c drops below the size and d enters.
        var a2 = a with { GlobalRank = 3 };
        var b2 = b with { GlobalRank = 1 };
        var c2 = c with { GlobalRank = 5 };
        var d2 = d with { GlobalRank = 2 };
        var after = FocusLists.Build([a2, b2, c2, d2], FocusScope.ForGlobal, Small); // b d a

        var moves = FocusMovements.Compare(before, after, ById(a2, b2, c2, d2), false, Small);

        moves.ShouldContain(new FocusMovement(d.InstrumentId, FocusChange.Entered, null, 2, 5, FocusReason.Score, null));
        moves.ShouldContain(new FocusMovement(b.InstrumentId, FocusChange.Moved, 2, 1, 5, FocusReason.Score, null));
        moves.ShouldContain(new FocusMovement(a.InstrumentId, FocusChange.Moved, 1, 3, 5, FocusReason.Score, null));
        moves.ShouldContain(new FocusMovement(c.InstrumentId, FocusChange.Exited, 3, 4, 5, FocusReason.Score, null)); // still scored, rank 4 now (the list holds 3)
    }

    [Theory]
    [InlineData(FunnelReason.Filter, "dilution", FocusReason.Filter)]
    [InlineData(FunnelReason.Data, "stale-price", FocusReason.Data)]
    public void ACompanyThatFailsARule_ExitsWithTheRuleAndTheStageItStoppedAt(FunnelReason reason, string rule, FocusReason expected)
    {
        var a = Scored("a", 1);
        var before = FocusLists.Build([a], FocusScope.ForGlobal, Small);
        var failed = a with { GlobalRank = null, Stage = 2, Reason = reason, FailedRule = rule };

        var moves = FocusMovements.Compare(before, FocusLists.Build([failed], FocusScope.ForGlobal, Small), ById(failed), false, Small);

        moves.ShouldBe([new FocusMovement(a.InstrumentId, FocusChange.Exited, 1, null, 2, expected, rule)]);
    }

    [Fact]
    public void ACompanyThatIsNoLongerEvaluated_ExitsForNoData()
    {
        var a = Scored("a", 1);
        var before = FocusLists.Build([a], FocusScope.ForGlobal, Small);

        var moves = FocusMovements.Compare(before, FocusLists.Build([], FocusScope.ForGlobal, Small), ById(), false, Small);

        moves.ShouldBe([new FocusMovement(a.InstrumentId, FocusChange.Exited, 1, null, null, FocusReason.Data, "not-evaluated")]);
    }

    [Fact]
    public void ACompanyPushedOutByTheSectorCap_SaysSo_NotThatItsScoreFell()
    {
        var capped = new FunnelParameters { FocusSize = 3, MaxPerSectorGlobal = 2 };
        var t = Enumerable.Range(1, 3).Select(i => Scored($"t{i}", i)).ToList();
        var h = Scored("h1", 4, "health");
        var before = FocusLists.Build([t[0], t[1], h, t[2]], FocusScope.ForGlobal, new FunnelParameters { FocusSize = 3, MaxPerSectorGlobal = 3 }); // t1 t2 t3

        var after = FocusLists.Build([t[0], t[1], t[2], h], FocusScope.ForGlobal, capped); // t1 t2 h1: t3 is third of technology
        var moves = FocusMovements.Compare(before, after, ById([.. t, h]), false, capped);

        moves.ShouldContain(new FocusMovement(t[2].InstrumentId, FocusChange.Exited, 3, null, 5, FocusReason.Score, "sector-cap"));
    }

    [Fact]
    public void ACompanyBelowTheFocusSizeEvenWithoutTheCap_FellByScore_NotByTheCap()
    {
        var capped = new FunnelParameters { FocusSize = 2, MaxPerSectorGlobal = 2 };
        var t = Enumerable.Range(1, 3).Select(i => Scored($"t{i}", i)).ToList();
        var before = FocusLists.Build(t, FocusScope.ForGlobal, new FunnelParameters { FocusSize = 3, MaxPerSectorGlobal = 3 }); // t1 t2 t3
        var h = Scored("h1", 3, "health");
        var after = FocusLists.Build([t[0], t[1], h, t[2]], FocusScope.ForGlobal, capped); // t3 is fourth uncapped: beyond the size

        var moves = FocusMovements.Compare(before, after, ById([.. t, h]), false, capped);

        moves.Single(m => m.InstrumentId == t[2].InstrumentId).Detail.ShouldBeNull();
    }

    [Fact]
    public void WhenTheParametersChanged_EveryMovementCarriesParams_WithTheOriginalReasonInTheDetail()
    {
        var a = Scored("a", 1);
        var b = Scored("b", 2);
        var before = FocusLists.Build([a], FocusScope.ForGlobal, Small);
        var failed = a with { GlobalRank = null, Stage = 2, Reason = FunnelReason.Filter, FailedRule = "dilution" };

        var moves = FocusMovements.Compare(before, FocusLists.Build([failed, b], FocusScope.ForGlobal, Small), ById(failed, b), true, Small);

        moves.Select(m => m.Reason).ShouldAllBe(r => r == FocusReason.Params);
        moves.Single(m => m.Change == FocusChange.Exited).Detail.ShouldBe("filter:dilution");
        moves.Single(m => m.Change == FocusChange.Entered).Detail.ShouldBe("score");
    }

    [Fact]
    public void AListThatDidNotChange_HasNoMovements()
    {
        var a = Scored("a", 1);
        var list = FocusLists.Build([a], FocusScope.ForGlobal, Small);

        FocusMovements.Compare(list, list, ById(a), false, Small).ShouldBeEmpty();
    }

    // ---- history

    [Fact]
    public void TheStandingCountsTheRunsInFocusAndTheTimesEntered()
    {
        var t = new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero);
        (int, DateTimeOffset, FocusChange)[] events =
        [
            (1, t, FocusChange.Entered),
            (2, t.AddDays(7), FocusChange.Moved),
            (3, t.AddDays(14), FocusChange.Exited),
            (5, t.AddDays(28), FocusChange.Entered),
        ];

        FocusHistory.At(events, 4).ShouldBe(new FocusStanding(false, null, 0, 1));
        FocusHistory.At(events, 2).ShouldBe(new FocusStanding(true, t, 2, 1));
        FocusHistory.At(events, 7).ShouldBe(new FocusStanding(true, t.AddDays(28), 3, 2));
    }
}

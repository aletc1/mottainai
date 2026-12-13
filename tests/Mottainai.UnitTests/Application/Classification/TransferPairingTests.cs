using Mottainai.Web.Application.Classification;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.UnitTests.Application.Classification;

/// <summary>When two movements are the two legs of one transfer between the family's accounts, and when they are left for a person.</summary>
public class TransferPairingTests
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly Guid C = Guid.NewGuid();
    private static readonly Guid Transfers = Guid.NewGuid();
    private static readonly ClassificationState Nothing = new(null, MovementType.Expense, null, null, false, []);

    private static TransferPairing.Leg Leg(decimal amount, Guid account, int day, string currency = "EUR", ClassificationState? after = null) =>
        new(Guid.NewGuid(), account, new DateOnly(2026, 3, 1).AddDays(day), amount, currency, Nothing, after ?? Nothing);

    [Fact]
    public void ACreditAndADebitOfTheSameAmountOnTwoAccountsOnTheSameDay_AreAPair()
    {
        var debit = Leg(-2000m, A, 0);
        var credit = Leg(2000m, B, 0);

        var pairs = TransferPairing.Match([debit, credit]);

        pairs.ShouldHaveSingleItem().ShouldBe((credit, debit));
    }

    [Fact]
    public void TheWindowIsThreeDays_Inclusive()
    {
        TransferPairing.Match([Leg(-100m, A, 0), Leg(100m, B, TransferPairing.WindowDays)]).Count.ShouldBe(1);
        TransferPairing.Match([Leg(-100m, A, 0), Leg(100m, B, TransferPairing.WindowDays + 1)]).ShouldBeEmpty();
    }

    [Fact]
    public void TheSameAccount_TwoDebits_AnotherAmountAndAnotherCurrency_AreNotAPair()
    {
        TransferPairing.Match([Leg(-100m, A, 0), Leg(100m, A, 0)]).ShouldBeEmpty();
        TransferPairing.Match([Leg(-100m, A, 0), Leg(-100m, B, 0)]).ShouldBeEmpty();
        TransferPairing.Match([Leg(-100m, A, 0), Leg(100.01m, B, 0)]).ShouldBeEmpty();
        TransferPairing.Match([Leg(-100m, A, 0, "EUR"), Leg(100m, B, 0, "DKK")]).ShouldBeEmpty();
    }

    [Fact]
    public void TwoEquallyCloseCandidates_AreAmbiguous_AndNeitherIsPaired()
    {
        // One credit and two debits of the same amount on other accounts, the same distance away: it could be either, so a person decides.
        TransferPairing.Match([Leg(100m, B, 0), Leg(-100m, A, 1), Leg(-100m, C, -1)]).ShouldBeEmpty();
    }

    [Fact]
    public void TheClosestCandidateWins_WhenItIsTheOtherOnesClosestToo()
    {
        var credit = Leg(100m, B, 0);
        var near = Leg(-100m, A, 1);
        var far = Leg(-100m, C, 3);

        TransferPairing.Match([credit, near, far]).ShouldHaveSingleItem().ShouldBe((credit, near));
    }

    [Fact]
    public void TwoMonthlyTransfers_AreEachPairedWithTheirOwn()
    {
        var march = (Leg(-2000m, A, 0), Leg(2000m, B, 0));
        var april = (Leg(-2000m, A, 31), Leg(2000m, B, 31));

        var pairs = TransferPairing.Match([march.Item1, march.Item2, april.Item1, april.Item2]);

        pairs.Count.ShouldBe(2);
        pairs.ShouldContain((march.Item2, march.Item1));
        pairs.ShouldContain((april.Item2, april.Item1));
    }

    [Fact]
    public void WhatARuleAPersonOrTheMccMapAlreadyClassified_IsNotALeg()
    {
        var rule = Nothing with { CategoryId = Guid.NewGuid(), Source = ClassificationSource.Rule, RuleId = Guid.NewGuid() };
        var mcc = Nothing with { CategoryId = Guid.NewGuid(), Source = ClassificationSource.Mcc };
        var manual = Nothing with { CategoryId = Guid.NewGuid(), Source = ClassificationSource.Manual, Locked = true };
        var transfer = Nothing with { MovementType = MovementType.InternalTransfer };

        foreach (var state in new[] { rule, mcc, manual, transfer })
        {
            TransferPairing.CanBeALeg(state).ShouldBeFalse();
            TransferPairing.Match([Leg(-100m, A, 0, after: state), Leg(100m, B, 0)]).ShouldBeEmpty();
        }

        TransferPairing.CanBeALeg(Nothing).ShouldBeTrue();
    }

    [Fact]
    public void AsATransfer_PutsTheMovementInTheTransferNode_AsSystem_KeepingItsTags()
    {
        var tag = new TagState(Guid.NewGuid(), TagSource.Manual, null);
        var state = Nothing with { Tags = [tag], RuleId = Guid.NewGuid() };

        var after = TransferPairing.AsTransfer(state, Transfers);

        (after.CategoryId, after.MovementType, after.Source, after.RuleId, after.Locked).ShouldBe((Transfers, MovementType.InternalTransfer, ClassificationSource.System, null, false));
        after.Tags.ShouldBe([tag]);
    }
}

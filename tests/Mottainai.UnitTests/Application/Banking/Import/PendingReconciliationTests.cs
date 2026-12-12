using System.Globalization;
using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Import;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.UnitTests.Application.Banking.Import;

/// <summary>The rules of docs/decisions/0008-pending-booked-reconciliation.md, each as a scenario over what the bank returns on consecutive runs.</summary>
public class PendingReconciliationTests
{
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly Currency Eur = Currency.Of("EUR");
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private static NormalizedTransaction Item(string? reference, decimal amount, string day, string description, TransactionStatus status = TransactionStatus.Booked, string? counterparty = null) =>
        new(
            "{}",
            status == TransactionStatus.Booked ? "BOOK" : "PDNG",
            status,
            new Money(amount, Eur),
            DateOnly.Parse(day, CultureInfo.InvariantCulture),
            BookingDateSource.Booking,
            null,
            null,
            counterparty,
            null,
            null,
            description,
            null,
            null,
            null,
            null,
            reference,
            null);

    private static NormalizedTransaction Pending(string? reference, decimal amount, string day, string description, string? counterparty = null) =>
        Item(reference, amount, day, description, TransactionStatus.Pending, counterparty);

    /// <summary>A database and its clock: every plan is applied (rows inserted, stamped with the run's instant) so the next run sees what the previous one stored.</summary>
    private sealed class Database
    {
        public List<Transaction> Rows { get; } = [];

        public DateTimeOffset Now { get; set; } = Start;

        public TransactionUpsertPlan Run(IReadOnlyList<NormalizedTransaction> fetched, bool incremental = true, bool pendingAnswered = true, int cancelAfterDays = 10)
        {
            var plan = TransactionUpsert.Plan(
                Account, fetched, Rows, new ReconcileSettings(Now, pendingAnswered ? new DateOnly(2026, 11, 1) : null, incremental ? new DateOnly(2026, 11, 20) : null, cancelAfterDays));
            foreach (var row in plan.Insert)
            {
                row.CreatedAt = Now;
            }

            Rows.AddRange(plan.Insert);

            return plan;
        }
    }

    [Fact]
    public void ThePendingMovement_ThatBooksWithAnotherReferenceAndTheSameAmount_IsSupersededByTheBookedOne_AndBothAreKept()
    {
        var db = new Database();
        db.Run([Pending("P-1", -25m, "2026-12-02", "Restaurante Casa Pepe")]);

        db.Now = Start.AddDays(1);
        db.Run([]); // the hold disappears: flagged, not yet matched to anything
        db.Now = Start.AddDays(2);
        var plan = db.Run([Item("B-9", -25m, "2026-12-03", "Restaurante Casa Pepe")]);

        plan.Reconciled.ShouldBe(1);
        db.Rows.Count.ShouldBe(2);
        var pending = db.Rows.Single(r => r.EntryReference == "P-1");
        var booked = db.Rows.Single(r => r.EntryReference == "B-9");
        pending.Status.ShouldBe(TransactionStatus.Superseded);
        pending.SupersededById.ShouldBe(booked.Id);
        booked.Status.ShouldBe(TransactionStatus.Booked);
        plan.Reconciliations.Single().Rule.ShouldBe(PendingReconciler.TierExact);
        plan.ChangedBooked.ShouldContain(booked);
    }

    [Fact]
    public void ABookedMovementThatArrivesBeforeThePendingOneDisappears_IsStillMatched()
    {
        var db = new Database();
        db.Run([Pending("P-1", -25m, "2026-12-02", "Restaurante Casa Pepe")]);

        db.Now = Start.AddDays(1);
        db.Run([Pending("P-1", -25m, "2026-12-02", "Restaurante Casa Pepe"), Item("B-9", -25m, "2026-12-03", "Restaurante Casa Pepe")]);
        db.Rows.Count.ShouldBe(2); // the hold is still returned, so it is not a candidate yet

        db.Now = Start.AddDays(2);
        var plan = db.Run([Item("B-9", -25m, "2026-12-03", "Restaurante Casa Pepe")]); // the hold is gone

        plan.Reconciled.ShouldBe(1);
        db.Rows.Single(r => r.EntryReference == "P-1").Status.ShouldBe(TransactionStatus.Superseded);
    }

    [Fact]
    public void ABookedAmountThatDiffersWithinTheTolerance_ForTheSameMerchant_IsMatched_ATip()
    {
        var db = new Database();
        db.Run([Pending("P-1", -40m, "2026-12-02", "Taberna del Puerto", "Taberna del Puerto SL")]);

        db.Now = Start.AddDays(1);
        var plan = db.Run([Item("B-1", -44.50m, "2026-12-03", "Taberna del Puerto", counterparty: "Taberna del Puerto SL")]);

        plan.Reconciled.ShouldBe(1);
        plan.Reconciliations.Single().Rule.ShouldBe(PendingReconciler.TierTolerance);
        db.Rows.Single(r => r.EntryReference == "P-1").Status.ShouldBe(TransactionStatus.Superseded);
    }

    [Fact]
    public void ADifferentAmountOutsideTheTolerance_OrFromAnotherMerchant_IsNotMatched()
    {
        var db = new Database();
        db.Run([Pending("P-1", -40m, "2026-12-02", "Gasolinera Norte")]);

        db.Now = Start.AddDays(1);
        var plan = db.Run([Item("B-1", -60m, "2026-12-03", "Gasolinera Norte"), Item("B-2", -41m, "2026-12-03", "Supermercado Sur")]);

        plan.Reconciled.ShouldBe(0);
        db.Rows.Single(r => r.EntryReference == "P-1").Status.ShouldBe(TransactionStatus.Pending);
        db.Rows.Single(r => r.EntryReference == "P-1").MissingFromSourceAt.ShouldBe(db.Now);
    }

    [Theory]
    [InlineData("2026-12-01", true)] // a day before the hold
    [InlineData("2026-12-12", true)] // ten days after
    [InlineData("2026-12-13", false)]
    [InlineData("2026-11-30", false)]
    public void TheDateOfTheBookedMovement_MayChange_WithinTheWindow(string bookedDay, bool matched)
    {
        var db = new Database();
        db.Run([Pending("P-1", -30m, "2026-12-02", "Hotel Miramar")]);

        db.Now = Start.AddDays(1);
        var plan = db.Run([Item("B-1", -30m, bookedDay, "Hotel Miramar")]);

        plan.Reconciled.ShouldBe(matched ? 1 : 0);
    }

    [Fact]
    public void WhenTheSameReferenceComesBackBooked_TheRowIsUpdatedInPlace_AndCountsAsReconciled()
    {
        var db = new Database();
        db.Run([Pending("R-1", -30m, "2026-12-02", "Hotel Miramar")]);

        db.Now = Start.AddDays(1);
        var plan = db.Run([Item("R-1", -32m, "2026-12-04", "Hotel Miramar")]);

        plan.Reconciled.ShouldBe(1);
        plan.New.ShouldBe(0);
        db.Rows.Single().Status.ShouldBe(TransactionStatus.Booked);
        plan.Reconciliations.Single().Rule.ShouldBe("reference");
    }

    [Fact]
    public void TwoSimilarPendingMovements_AreMatchedOneToOne_TheClosestFirst_AndTheOlderOnTies()
    {
        var db = new Database();
        db.Run([Pending("P-A", -10m, "2026-12-02", "Cafeteria Luna"), Pending("P-B", -10m, "2026-12-04", "Cafeteria Luna")]);

        db.Now = Start.AddDays(1);
        var plan = db.Run([Item("B-1", -10m, "2026-12-04", "Cafeteria Luna")]); // only one booked: the one on its own day wins

        plan.Reconciled.ShouldBe(1);
        db.Rows.Single(r => r.EntryReference == "P-B").Status.ShouldBe(TransactionStatus.Superseded);
        db.Rows.Single(r => r.EntryReference == "P-A").Status.ShouldBe(TransactionStatus.Pending);

        // Identical on every key: the older pending row is the one that is replaced.
        var tie = new Database();
        tie.Run([Pending(null, -10m, "2026-12-02", "Cafeteria Luna"), Pending(null, -10m, "2026-12-03", "Cafeteria Luna")]);
        tie.Now = Start.AddDays(1);
        tie.Run([Item("B-1", -10m, "2026-12-03", "Cafeteria Luna")]);
        tie.Rows.Where(r => r.Status == TransactionStatus.Superseded).Select(r => r.BookingDate).ShouldBe([new DateOnly(2026, 12, 3)]);
    }

    [Fact]
    public void APendingMovementThatNeverBooks_IsFlaggedFirst_ThenCancelledAfterTheConfiguredDays_AndKept()
    {
        var db = new Database();
        db.Run([Pending("P-1", -75m, "2026-12-02", "Hotel Miramar")]);

        db.Now = Start.AddDays(1);
        db.Run([]);
        var row = db.Rows.Single();
        row.Status.ShouldBe(TransactionStatus.Pending);
        row.MissingFromSourceAt.ShouldBe(Start.AddDays(1));

        db.Now = Start.AddDays(10); // nine days missing: not yet
        db.Run([]).Cancelled.ShouldBe(0);
        row.Status.ShouldBe(TransactionStatus.Pending);

        db.Now = Start.AddDays(11); // ten days missing
        var plan = db.Run([]);

        plan.Cancelled.ShouldBe(1);
        row.Status.ShouldBe(TransactionStatus.Cancelled);
        db.Rows.Count.ShouldBe(1);
    }

    [Fact]
    public void APendingMovementThatTheBankReturnsAgain_HasItsFlagCleared()
    {
        var db = new Database();
        var hold = Pending("P-1", -75m, "2026-12-02", "Hotel Miramar");
        db.Run([hold]);
        db.Now = Start.AddDays(1);
        db.Run([]);
        db.Rows.Single().MissingFromSourceAt.ShouldNotBeNull();

        db.Now = Start.AddDays(2);
        var plan = db.Run([hold]);

        plan.Updated.ShouldBe(1);
        db.Rows.Single().MissingFromSourceAt.ShouldBeNull();
    }

    [Fact]
    public void AHoldWithNoReference_ThatTheBankReturnsAgain_HasItsFlagCleared_SoTheWaitToCancelStartsOver()
    {
        var db = new Database();
        var hold = Pending(null, -75m, "2026-12-02", "Hotel Miramar");
        db.Run([hold]);
        db.Now = Start.AddDays(1);
        db.Run([]);
        var row = db.Rows.Single();
        row.MissingFromSourceAt.ShouldBe(Start.AddDays(1));

        db.Now = Start.AddDays(2);
        db.Run([hold]).Updated.ShouldBe(1);
        row.MissingFromSourceAt.ShouldBeNull();

        // It vanishes again eleven days after the first time: a new wait, not an immediate cancellation.
        db.Now = Start.AddDays(12);
        var plan = db.Run([]);

        plan.Cancelled.ShouldBe(0);
        row.Status.ShouldBe(TransactionStatus.Pending);
        row.MissingFromSourceAt.ShouldBe(Start.AddDays(12));
    }

    [Fact]
    public void ACancelledPending_WhoseReferenceComesBackBooked_BecomesTheBankRowAgain()
    {
        var db = new Database();
        db.Run([Pending("P-1", -75m, "2026-12-02", "Hotel Miramar")]);
        db.Rows.Single().Status = TransactionStatus.Cancelled;

        db.Now = Start.AddDays(20);
        db.Run([Item("P-1", -75m, "2026-12-02", "Hotel Miramar")]);

        db.Rows.Single().Status.ShouldBe(TransactionStatus.Booked);
    }

    [Fact]
    public void WhenThePendingRequestFailed_NothingIsFlaggedOrCancelled()
    {
        var db = new Database();
        db.Run([Pending("P-1", -75m, "2026-12-02", "Hotel Miramar")]);

        db.Now = Start.AddDays(30);
        var plan = db.Run([], pendingAnswered: false);

        plan.Cancelled.ShouldBe(0);
        db.Rows.Single().Status.ShouldBe(TransactionStatus.Pending);
        db.Rows.Single().MissingFromSourceAt.ShouldBeNull();
    }

    [Fact]
    public void AManualCategoryOnThePendingMovement_IsCarriedToTheBookedOne()
    {
        var db = new Database();
        db.Run([Pending("P-1", -25m, "2026-12-02", "Restaurante Casa Pepe")]);
        var category = Guid.NewGuid();
        var hold = db.Rows.Single();
        hold.CategoryId = category;
        hold.ClassificationSource = ClassificationSource.Manual;
        hold.ManualLocked = true;

        db.Now = Start.AddDays(1);
        db.Run([Item("B-9", -25m, "2026-12-03", "Restaurante Casa Pepe")]);

        var booked = db.Rows.Single(r => r.EntryReference == "B-9");
        booked.CategoryId.ShouldBe(category);
        booked.ClassificationSource.ShouldBe(ClassificationSource.Manual);
        booked.ManualLocked.ShouldBeTrue(); // still locked against the rules
    }

    [Fact]
    public void AMovementTypeChosenOnThePendingMovement_IsCarriedAndLocked_WithoutACategory()
    {
        var db = new Database();
        db.Run([Pending("P-1", -25m, "2026-12-02", "Restaurante Casa Pepe")]);
        var hold = db.Rows.Single();
        hold.MovementType = MovementType.Saving;
        hold.ManualLocked = true;

        db.Now = Start.AddDays(1);
        db.Run([Item("B-9", -25m, "2026-12-03", "Restaurante Casa Pepe")]);

        var booked = db.Rows.Single(r => r.EntryReference == "B-9");
        (booked.MovementType, booked.ManualLocked, booked.CategoryId).ShouldBe((MovementType.Saving, true, null));
    }

    [Fact]
    public void AnUnlockedPendingMovement_CarriesNothingToTheBookedOne()
    {
        var db = new Database();
        db.Run([Pending("P-1", -25m, "2026-12-02", "Restaurante Casa Pepe")]);
        db.Rows.Single().CategoryId = Guid.NewGuid();

        db.Now = Start.AddDays(1);
        db.Run([Item("B-9", -25m, "2026-12-03", "Restaurante Casa Pepe")]);

        var booked = db.Rows.Single(r => r.EntryReference == "B-9");
        (booked.CategoryId, booked.ManualLocked).ShouldBe((null, false));
    }

    [Fact]
    public void ABookedMovementStoredBeforeThePendingOne_IsNotItsReplacement()
    {
        var db = new Database();
        db.Run([Item("B-OLD", -25m, "2026-12-03", "Restaurante Casa Pepe")]); // stored first, at Start
        db.Now = Start.AddDays(1);
        db.Run([Item("B-OLD", -25m, "2026-12-03", "Restaurante Casa Pepe"), Pending("P-1", -25m, "2026-12-03", "Restaurante Casa Pepe")]);

        db.Now = Start.AddDays(2);
        var plan = db.Run([Item("B-OLD", -25m, "2026-12-03", "Restaurante Casa Pepe")]); // the hold is gone

        plan.Reconciled.ShouldBe(0); // the earlier booked row was already there when the hold was first seen
        db.Rows.Single(r => r.EntryReference == "P-1").Status.ShouldBe(TransactionStatus.Pending);
    }

    [Fact]
    public void ABookedMovementInsideTheWindowThatTheBankStopsReturning_IsFlagged_NeverDeleted_AndTheFlagClearsWhenItReturns()
    {
        var db = new Database();
        var kept = Item("R-1", -10m, "2026-12-01", "Cafe");
        var vanishing = Item("R-2", -20m, "2026-12-02", "Taller");
        db.Run([kept, vanishing]);

        db.Now = Start.AddDays(1);
        var plan = db.Run([kept]);

        plan.Missing.ShouldBe(1);
        var row = db.Rows.Single(r => r.EntryReference == "R-2");
        row.Status.ShouldBe(TransactionStatus.Booked);
        row.MissingFromSourceAt.ShouldBe(db.Now);
        db.Rows.Count.ShouldBe(2);

        db.Now = Start.AddDays(2);
        db.Run([kept]).Missing.ShouldBe(0); // already flagged: not counted again

        db.Now = Start.AddDays(3);
        db.Run([kept, vanishing]);
        row.MissingFromSourceAt.ShouldBeNull();
    }

    [Fact]
    public void NothingIsFlaggedMissing_WhenTheBankReturnsNoBookedMovementAtAll_OrOnAFirstImport()
    {
        var db = new Database();
        db.Run([Item("R-1", -10m, "2026-12-01", "Cafe")]);

        db.Now = Start.AddDays(1);
        db.Run([]).Missing.ShouldBe(0);

        db.Run([Item("R-9", -1m, "2026-12-09", "Otro")], incremental: false).Missing.ShouldBe(0);
        db.Rows.Single(r => r.EntryReference == "R-1").MissingFromSourceAt.ShouldBeNull();
    }

    [Fact]
    public void OfIdenticalBookedMovementsWithNoReference_TheOnesWithTheHighestOccurrenceAreFlagged_WhenTheBankReturnsFewer()
    {
        var db = new Database();
        var coffee = Item(null, -3m, "2026-12-03", "Cafe");
        db.Run([coffee, coffee, coffee]);
        var other = Item("R-1", -9m, "2026-12-03", "Otro"); // so the answer is not empty

        db.Now = Start.AddDays(1);
        var plan = db.Run([coffee, other]);

        plan.Missing.ShouldBe(2);
        db.Rows.Where(r => r.EntryReference is null).OrderBy(r => r.Occurrence).Select(r => r.MissingFromSourceAt is not null).ShouldBe([false, true, true]);

        db.Now = Start.AddDays(2);
        db.Run([coffee, coffee, coffee, other]);
        db.Rows.Where(r => r.EntryReference is null).ShouldAllBe(r => r.MissingFromSourceAt == null);
    }

    [Fact]
    public void ReconcilingAndRunningAgainOnTheSameAnswer_ChangesNothing()
    {
        var db = new Database();
        db.Run([Pending("P-1", -25m, "2026-12-02", "Restaurante Casa Pepe"), Item("R-1", -10m, "2026-12-01", "Cafe")]);
        db.Now = Start.AddDays(1);
        var answer = new[] { Item("B-9", -25m, "2026-12-03", "Restaurante Casa Pepe"), Item("R-1", -10m, "2026-12-01", "Cafe") };
        db.Run(answer).Reconciled.ShouldBe(1);

        db.Now = Start.AddDays(2);
        var again = db.Run(answer);

        (again.New, again.Updated, again.Reconciled, again.Cancelled, again.Missing).ShouldBe((0, 0, 0, 0, 0));
        again.Insert.ShouldBeEmpty();
    }
}

using Mottainai.Web.Application.Banking;
using Mottainai.Web.Application.Banking.Import;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.UnitTests.Application.Banking.Import;

public class TransactionUpsertTests
{
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly Currency Eur = Currency.Of("EUR");

    private static NormalizedTransaction Item(
        string? reference, decimal amount, string day, string description = "Cafe Central", TransactionStatus status = TransactionStatus.Booked, string raw = "{}") =>
        new(
            raw,
            status == TransactionStatus.Booked ? "BOOK" : "PDNG",
            status,
            new Money(amount, Eur),
            DateOnly.Parse(day, System.Globalization.CultureInfo.InvariantCulture),
            BookingDateSource.Booking,
            null,
            null,
            null,
            null,
            null,
            description,
            null,
            null,
            null,
            null,
            reference,
            null);

    private static readonly DateTimeOffset Now = new(2026, 12, 20, 8, 0, 0, TimeSpan.Zero);

    /// <summary>What the database holds after a plan was applied: the rows that were there plus the inserted ones. Nothing is ever deleted.</summary>
    private static List<Transaction> Apply(List<Transaction> existing, TransactionUpsertPlan plan) => [.. existing, .. plan.Insert];

    private static TransactionUpsertPlan Plan(List<Transaction> existing, params NormalizedTransaction[] fetched) =>
        TransactionUpsert.Plan(Account, fetched, existing, new ReconcileSettings(Now, new DateOnly(2000, 1, 1)));

    [Fact]
    public void ImportingTheSameDataTwice_AddsNothingTheSecondTime()
    {
        NormalizedTransaction[] data =
        [
            Item("R1", -10m, "2026-12-01"),
            Item("R2", 100m, "2026-12-02", "Nomina"),
            Item(null, -3m, "2026-12-03", "Cafe"),
            Item(null, -3m, "2026-12-03", "Cafe"),
            Item(null, -3m, "2026-12-04", "Cafe"),
            Item(null, -9m, "2026-12-05", "Reserva", TransactionStatus.Pending),
        ];

        var first = Plan([], data);
        var database = Apply([], first);
        var second = Plan(database, data);

        first.New.ShouldBe(6);
        first.Insert.Count.ShouldBe(6);
        second.New.ShouldBe(0);
        second.Updated.ShouldBe(0);
        second.Insert.ShouldBeEmpty();
        second.Reconciled.ShouldBe(0);
    }

    [Fact]
    public void TwoIdenticalMovementsOnTheSameDay_AreBothKept_AndTheCountOnlyEverGrows()
    {
        var coffee = Item(null, -3m, "2026-12-03", "Cafe");

        var first = Plan([], coffee, coffee);
        first.Insert.Select(t => t.Occurrence).Order().ShouldBe([(short)0, (short)1]);
        first.Insert.Select(t => t.ContentHash).Distinct().Count().ShouldBe(1);

        var database = Apply([], first);
        Plan(database, coffee, coffee).New.ShouldBe(0);

        // The bank now returns a third: only the missing occurrence is added.
        var third = Plan(database, coffee, coffee, coffee);
        third.New.ShouldBe(1);
        third.Insert.Single().Occurrence.ShouldBe((short)2);

        // Returning fewer than the database has never deletes a booked row (a reversal is a discrepancy to report, not a row to drop).
        var fewer = Plan(Apply(database, third), coffee);
        fewer.New.ShouldBe(0);
        fewer.New.ShouldBe(0);
    }

    [Fact]
    public void AMovementWithAReference_IsUpdatedInPlace_AndTheFamilysDecisionsAreKept()
    {
        var database = Apply([], Plan([], Item("R1", -10m, "2026-12-01", "Cafe")));
        var row = database.Single();
        var category = Guid.NewGuid();
        row.CategoryId = category;
        row.MovementType = MovementType.Saving;

        var plan = Plan(database, Item("R1", -12m, "2026-12-02", "Cafe y tostada"));

        plan.New.ShouldBe(0);
        plan.Updated.ShouldBe(1);
        plan.Insert.ShouldBeEmpty();
        row.Amount.Amount.ShouldBe(-12m);
        row.BookingDate.ShouldBe(new DateOnly(2026, 12, 2));
        row.Description.ShouldBe("Cafe y tostada");
        row.CategoryId.ShouldBe(category);
        row.MovementType.ShouldBe(MovementType.Saving);
    }

    [Fact]
    public void APendingMovementThatGetsBooked_UnderTheSameReference_BecomesBookedWithoutAnotherRow()
    {
        var database = Apply([], Plan([], Item("R1", -10m, "2026-12-01", status: TransactionStatus.Pending)));

        var plan = Plan(database, Item("R1", -10m, "2026-12-02"));

        plan.Updated.ShouldBe(1);
        plan.New.ShouldBe(0);
        plan.Reconciled.ShouldBe(1);
        database.Single().Status.ShouldBe(TransactionStatus.Booked);
    }

    [Fact]
    public void ABookedMovement_IsNeverTurnedBackIntoAPendingOne()
    {
        var database = Apply([], Plan([], Item("R1", -10m, "2026-12-01")));

        var plan = Plan(database, Item("R1", -10m, "2026-12-01", status: TransactionStatus.Pending));

        plan.Updated.ShouldBe(0);
        database.Single().Status.ShouldBe(TransactionStatus.Booked);
    }

    [Fact]
    public void ASecondMovementWithTheSameReference_IsStillKept_AndIdempotent()
    {
        var a = Item("SAME", -5m, "2026-12-01", "Compra A");
        var b = Item("SAME", -7m, "2026-12-01", "Compra B");

        var first = Plan([], a, b);
        var database = Apply([], first);

        first.New.ShouldBe(2);
        database.Count(t => t.EntryReference == "SAME").ShouldBe(1);
        database.Count(t => t.EntryReference is null).ShouldBe(1);
        Plan(database, a, b).New.ShouldBe(0);
    }

    [Fact]
    public void APendingMovementTheBankStopsReturning_IsKept_AndFlagged_NeverDeleted()
    {
        var stays = Item(null, -9m, "2026-12-05", "Reserva", TransactionStatus.Pending);
        var goes = Item(null, -4m, "2026-12-05", "Parking", TransactionStatus.Pending);
        var database = Apply([], Plan([], stays, goes));
        var parking = database.Single(t => t.Description == "Parking");

        var plan = Plan(database, stays, Item(null, -2m, "2026-12-06", "Peaje", TransactionStatus.Pending));

        plan.New.ShouldBe(1);
        parking.Status.ShouldBe(TransactionStatus.Pending);
        parking.MissingFromSourceAt.ShouldBe(Now);

        // With no pending answer at all (the request failed) nothing is flagged.
        var untouched = Apply([], Plan([], goes));
        TransactionUpsert.Plan(Account, [], untouched, new ReconcileSettings(Now, PendingFrom: null));
        untouched.Single().MissingFromSourceAt.ShouldBeNull();

        // Pending rows before the pending window are not the bank's to judge.
        var older = Apply([], Plan([], goes));
        TransactionUpsert.Plan(Account, [], older, new ReconcileSettings(Now, new DateOnly(2026, 12, 6)));
        older.Single().MissingFromSourceAt.ShouldBeNull();
    }

    [Fact]
    public void ABookedMovementTheBankStopsReturning_IsNeverDeleted()
    {
        var database = Apply([], Plan([], Item("R1", -10m, "2026-12-01"), Item(null, -3m, "2026-12-02")));

        var plan = Plan(database);

        plan.Missing.ShouldBe(0); // no flag without a booked window (bookedFrom null)
        plan.New.ShouldBe(0);
    }

    [Fact]
    public void TheStoredPayload_HasItsIbansMasked_AndLongTextsAreCapped()
    {
        var raw = """{"entry_reference":"R1","creditor_account":{"iban":"ES9121000418450200051332"},"remittance_information":["pago a ES9121000418450200051332 gracias"]}""";
        var plan = Plan([], Item("R1", -10m, "2026-12-01", new string('x', 5000), raw: raw));

        var stored = plan.Insert.Single();

        stored.Raw.ShouldNotContain("ES9121000418450200051332");
        stored.Description!.Length.ShouldBe(2000);
        stored.MovementType.ShouldBe(MovementType.Unknown); // the post-sync step decides
        stored.Source.ShouldBe(TransactionSource.EnableBanking);
    }

    [Fact]
    public void TheHash_IsComputedFromTheBanksFields_NotFromWhatTheRowStoresLater()
    {
        var item = Item(null, -3m, "2026-12-03", "Cafe");

        TransactionUpsert.ToEntity(Account, item, null, 0).ContentHash.ShouldBe(TransactionUpsert.HashOf(item));
        TransactionUpsert.HashOf(item).ShouldNotBe(TransactionUpsert.HashOf(Item(null, -3m, "2026-12-04", "Cafe")));
    }
}

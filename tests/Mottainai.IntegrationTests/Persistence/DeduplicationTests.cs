using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Persistence;

/// <summary>Docs: docs/decisions/0001-transaction-deduplication.md.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class DeduplicationTests(PostgresFixture postgres) : TwoFamiliesTestBase(postgres)
{
    private const string UniqueViolation = "23505";
    private static readonly DateOnly Day = new(2026, 11, 20);

    private async Task SaveAsync(params Mottainai.Web.Domain.Entities.Transaction[] transactions)
    {
        using var scope = Database.AsTenant(A.TenantId);
        await using var db = Database.NewContext();
        db.Transactions.AddRange(transactions);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private Task ShouldBeRejectedAsync(params Mottainai.Web.Domain.Entities.Transaction[] transactions) =>
        ShouldFailInDatabaseAsync(() => SaveAsync(transactions), UniqueViolation);

    [Fact]
    [Trait("Category", "Integration")]
    public async Task SameEntryReference_InTheSameAccount_IsRejected()
    {
        await SaveAsync(TenantTestData.NewTransaction(A.PersonalAccountId, "dup-ref", -1m, Day, "one"));

        await ShouldBeRejectedAsync(TenantTestData.NewTransaction(A.PersonalAccountId, "dup-ref", -2m, Day, "two"));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task SameEntryReference_InAnotherAccount_IsAccepted()
    {
        await SaveAsync(
            TenantTestData.NewTransaction(A.PersonalAccountId, "shared-ref", -1m, Day, "one"),
            TenantTestData.NewTransaction(A.JointAccountId, "shared-ref", -1m, Day, "one"));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TwoIdenticalCoffeesOnTheSameDay_AreBothKept_AndAThirdGetsTheNextOccurrence()
    {
        await SaveAsync(
            TenantTestData.NewTransaction(A.PersonalAccountId, null, -2.50m, Day, "CAFE CENTRAL", occurrence: 0),
            TenantTestData.NewTransaction(A.PersonalAccountId, null, -2.50m, Day, "CAFE CENTRAL", occurrence: 1));
        await SaveAsync(TenantTestData.NewTransaction(A.PersonalAccountId, null, -2.50m, Day, "CAFE CENTRAL", occurrence: 2));

        (await Database.ScalarAsync<long>($"SELECT count(*) FROM transactions WHERE bank_account_id = '{A.PersonalAccountId}' AND description = 'CAFE CENTRAL'")).ShouldBe(3);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSameOccurrenceTwice_IsRejected()
    {
        await SaveAsync(TenantTestData.NewTransaction(A.PersonalAccountId, null, -2.50m, Day, "CAFE NORTE", occurrence: 0));

        await ShouldBeRejectedAsync(TenantTestData.NewTransaction(A.PersonalAccountId, null, -2.50m, Day, "CAFE NORTE", occurrence: 0));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task IdenticalRows_OnAnotherDay_StartAgainAtOccurrenceZero()
    {
        await SaveAsync(
            TenantTestData.NewTransaction(A.PersonalAccountId, null, -2.50m, Day, "CAFE SUR", occurrence: 0),
            TenantTestData.NewTransaction(A.PersonalAccountId, null, -2.50m, Day.AddDays(1), "CAFE SUR", occurrence: 0));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task IdenticalRows_InAnotherAccount_DoNotCollide()
    {
        await SaveAsync(
            TenantTestData.NewTransaction(A.PersonalAccountId, null, -2.50m, Day, "CAFE ESTE", occurrence: 0),
            TenantTestData.NewTransaction(A.JointAccountId, null, -2.50m, Day, "CAFE ESTE", occurrence: 0));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task PendingRows_AreAReplaceableSet_ExemptFromTheHashIndex()
    {
        await SaveAsync(
            TenantTestData.NewTransaction(A.PersonalAccountId, null, -9m, Day, "PENDIENTE", occurrence: 0, status: TransactionStatus.Pending),
            TenantTestData.NewTransaction(A.PersonalAccountId, null, -9m, Day, "PENDIENTE", occurrence: 0, status: TransactionStatus.Pending),
            TenantTestData.NewTransaction(A.PersonalAccountId, null, -9m, Day, "PENDIENTE", occurrence: 0, status: TransactionStatus.Booked));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task RowsWithAnEntryReference_DoNotTakeAPartInTheHashIndex()
    {
        await SaveAsync(
            TenantTestData.NewTransaction(A.PersonalAccountId, "r-1", -3m, Day, "MISMO TEXTO", occurrence: 0),
            TenantTestData.NewTransaction(A.PersonalAccountId, "r-2", -3m, Day, "MISMO TEXTO", occurrence: 0));
    }
}

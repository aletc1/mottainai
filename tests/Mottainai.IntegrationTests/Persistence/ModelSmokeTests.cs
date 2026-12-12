using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;

namespace Mottainai.IntegrationTests.Persistence;

[Collection(PostgresCollectionDefinition.Name)]
public class ModelSmokeTests(PostgresFixture postgres)
{
    [Fact]
    [Trait("Category", "Integration")]
    public async Task Migrations_ApplyOnAnEmptyDatabase_AndAFamilyRoundTrips()
    {
        await using var database = await TestDatabase.CreateAsync(postgres);

        var family = await TenantTestData.CreateFamilyAsync(database, "smoke");

        using var scope = database.AsTenant(family.TenantId);
        await using var db = database.NewContext();
        var transaction = await db.Transactions.SingleAsync(t => t.Id == family.TransactionId, TestContext.Current.CancellationToken);
        transaction.Amount.Amount.ShouldBe(-42.50m);
        transaction.Amount.Currency.Code.ShouldBe("EUR");
        transaction.CategoryId.ShouldBe(family.CategoryId);
        (await db.BankAccountHolders.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(3);
    }
}

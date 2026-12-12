using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Mottainai.IntegrationTests.Fixtures;

/// <summary>A migrated database with two families (A and B), each with a row in every tenant-scoped table.</summary>
public abstract class TwoFamiliesTestBase(PostgresFixture postgres) : IAsyncLifetime
{
    protected PostgresFixture Postgres { get; } = postgres;

    protected TestDatabase Database { get; private set; } = null!;

    protected Family A { get; private set; } = null!;

    protected Family B { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        Database = await TestDatabase.CreateAsync(Postgres);
        A = await TenantTestData.CreateFamilyAsync(Database, "family-a");
        B = await TenantTestData.CreateFamilyAsync(Database, "family-b");
    }

    public async ValueTask DisposeAsync()
    {
        await Database.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>Runs the save and asserts PostgreSQL rejected it with the given SQLSTATE (23503 foreign key, 23505 unique, 23514 check).</summary>
    protected static async Task ShouldFailInDatabaseAsync(Func<Task> save, string sqlState)
    {
        var exception = await Should.ThrowAsync<DbUpdateException>(save);

        exception.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(sqlState);
    }
}

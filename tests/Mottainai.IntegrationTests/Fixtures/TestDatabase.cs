using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Infrastructure.Persistence;
using Mottainai.Web.Infrastructure.Tenancy;
using Npgsql;

namespace Mottainai.IntegrationTests.Fixtures;

/// <summary>A freshly migrated database of its own, with the real context and the real ambient tenant scope.</summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private readonly NpgsqlDataSource _dataSource;

    private TestDatabase(string connectionString)
    {
        ConnectionString = connectionString;
        _dataSource = NpgsqlDataSource.Create(connectionString);
        Tenancy = new AmbientTenantContext(NullLogger<AmbientTenantContext>.Instance);
    }

    public string ConnectionString { get; }

    public AmbientTenantContext Tenancy { get; }

    public static async Task<TestDatabase> CreateAsync(PostgresFixture postgres)
    {
        // Migrated once per run into a template and copied: see PostgresFixture.CreateMigratedDatabaseAsync.
        var connectionString = await postgres.CreateMigratedDatabaseAsync(async template =>
        {
            await using var source = new TestDatabase(template);
            await using var db = source.NewContext();
            await db.Database.MigrateAsync();
        });

        return new TestDatabase(connectionString);
    }

    /// <summary>An empty database migrated only up to <paramref name="targetMigration"/> (a name such as <c>20261212201920_S7SyncWindowPlanned</c>), to test a migration against older data.</summary>
    public static async Task<TestDatabase> CreateAtAsync(PostgresFixture postgres, string targetMigration)
    {
        var database = new TestDatabase(await postgres.CreateDatabaseAsync());
        await using var db = database.NewContext();
        await Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<IMigrator>(db.Database).MigrateAsync(targetMigration);

        return database;
    }

    public MottainaiDbContext NewContext() =>
        new(
            new DbContextOptionsBuilder<MottainaiDbContext>().UseNpgsql(_dataSource).UseSnakeCaseNamingConvention().Options,
            Tenancy,
            TimeProvider.System);

    public IDisposable AsTenant(Guid tenantId) => ((ITenantScopeFactory)Tenancy).BeginTenantScope(tenantId);

    public IDisposable AsSystem() => ((ITenantScopeFactory)Tenancy).BeginSystemScope("integration test");

    public async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = await _dataSource.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql; // nosemgrep: csharp.lang.security.sqli.csharp-sqli.csharp-sqli (test helper: the SQL is written in the test source, never user input)
        return (T)(await command.ExecuteScalarAsync())!;
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var connection = await _dataSource.OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql; // nosemgrep: csharp.lang.security.sqli.csharp-sqli.csharp-sqli (test helper: the SQL is written in the test source, never user input)
        await command.ExecuteNonQueryAsync();
    }

    public ValueTask DisposeAsync() => _dataSource.DisposeAsync();
}

using Npgsql;
using Testcontainers.PostgreSql;

namespace Mottainai.IntegrationTests.Fixtures;

/// <summary>
/// One throwaway PostgreSQL container shared by every test in the <see cref="PostgresCollectionDefinition"/>.
/// It is unrelated to the persistent local development container (<c>mottainai-postgres</c>).
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    // Same major version as the local development container and Azure.
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();

    public string ConnectionString => _container.GetConnectionString();

    /// <summary>Creates an empty database in the shared container and returns its connection string, so each test class is isolated.</summary>
    public async Task<string> CreateDatabaseAsync()
    {
        var name = $"t_{Guid.NewGuid():N}";
        await using (var connection = new NpgsqlConnection(ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE DATABASE {name}";
            await command.ExecuteNonQueryAsync();
        }

        return new NpgsqlConnectionStringBuilder(ConnectionString) { Database = name, Pooling = false }.ConnectionString;
    }

    /// <summary>Runs a SQL script with psql inside the container as the superuser, with psql variables (<c>-v name=value</c>).</summary>
    public async Task RunScriptAsync(string database, string sql, IReadOnlyDictionary<string, string>? variables = null)
    {
        await _container.CopyAsync(System.Text.Encoding.UTF8.GetBytes(sql), "/tmp/script.sql");
        var command = new List<string> { "psql", "-U", "postgres", "-d", database, "-v", "ON_ERROR_STOP=1" };
        foreach (var (name, value) in variables ?? new Dictionary<string, string>())
        {
            command.AddRange(["-v", $"{name}={value}"]);
        }

        command.AddRange(["-f", "/tmp/script.sql"]);
        var result = await _container.ExecAsync(command);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"psql failed: {result.Stderr}");
        }
    }

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();
}

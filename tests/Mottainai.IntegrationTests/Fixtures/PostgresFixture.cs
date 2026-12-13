using Npgsql;
using Testcontainers.PostgreSql;

namespace Mottainai.IntegrationTests.Fixtures;

/// <summary>
/// One throwaway PostgreSQL container shared by every test class of the run (an assembly fixture).
/// It is unrelated to the persistent local development container (<c>mottainai-postgres</c>).
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    // Same major version as the local development container and Azure.
    // The database is thrown away at the end of the run, so durability is pure cost: no fsync, no synchronous commits (each test commits many times).
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17")
        .WithCommand("-c", "fsync=off", "-c", "synchronous_commit=off", "-c", "full_page_writes=off", "-c", "max_connections=1000")
        .Build();

    public string ConnectionString => _container.GetConnectionString();

    /// <summary>Creates an empty database in the shared container and returns its connection string, so each test class is isolated.</summary>
    private readonly SemaphoreSlim _templateLock = new(1, 1);
    private string? _template;

    /// <summary>An empty database (the caller migrates it, or the test is about the migrations themselves).</summary>
    public Task<string> CreateDatabaseAsync() => CreateDatabaseAsync(template: null);

    /// <summary>
    /// A database with the schema fully migrated. The migrations run once per test run, into a template database that is then copied (a file-level copy, a few
    /// tens of milliseconds) for each test: running every migration for every test is what made this suite slow.
    /// </summary>
    public async Task<string> CreateMigratedDatabaseAsync(Func<string, Task> migrate)
    {
        await _templateLock.WaitAsync();
        try
        {
            if (_template is null)
            {
                var connectionString = await CreateDatabaseAsync(template: null);
                await migrate(connectionString);
                _template = new NpgsqlConnectionStringBuilder(connectionString).Database!;
            }
        }
        finally
        {
            _templateLock.Release();
        }

        return await CreateDatabaseAsync(_template);
    }

    private async Task<string> CreateDatabaseAsync(string? template)
    {
        var name = $"t_{Guid.NewGuid():N}";
        await using (var connection = new NpgsqlConnection(ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = template is null ? $"CREATE DATABASE {name}" : $"CREATE DATABASE {name} TEMPLATE {template}";
            await command.ExecuteNonQueryAsync();
        }

        return new NpgsqlConnectionStringBuilder(ConnectionString) { Database = name, Pooling = false }.ConnectionString;
    }

    public async Task RunScriptAsync(string database, string sql, IReadOnlyDictionary<string, string>? variables = null)
    {
        // A file name of its own: classes run in parallel against this one container.
        var file = $"/tmp/script-{Guid.NewGuid():N}.sql";
        await _container.CopyAsync(System.Text.Encoding.UTF8.GetBytes(sql), file);
        var command = new List<string> { "psql", "-U", "postgres", "-d", database, "-v", "ON_ERROR_STOP=1" };
        foreach (var (name, value) in variables ?? new Dictionary<string, string>())
        {
            command.AddRange(["-v", $"{name}={value}"]);
        }

        command.AddRange(["-f", file]);
        var result = await _container.ExecAsync(command);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"psql failed: {result.Stderr}");
        }
    }

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();
}

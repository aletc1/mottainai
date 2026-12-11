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

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();
}

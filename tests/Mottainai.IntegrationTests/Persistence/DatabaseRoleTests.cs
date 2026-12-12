using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Infrastructure;
using Mottainai.Web.Infrastructure.Persistence;
using Npgsql;

namespace Mottainai.IntegrationTests.Persistence;

/// <summary>
/// Runs the very script the pipeline runs (infra/dbinit/roles.sql), then the migrate verb as the owner role, and checks what the
/// application role can and cannot do: data manipulation yes, DDL and the protected tables no.
/// </summary>
[Collection(PostgresCollectionDefinition.Name)]
public class DatabaseRoleTests(PostgresFixture postgres)
{
    private const string AccessDenied = "42501";

    /// <summary>
    /// roles.sql reaches caj-dbinit as an environment variable. Container Apps expands it like Kubernetes does, where a doubled dollar sign collapses to one,
    /// which turned <c>DO $$</c> into <c>DO $</c> and failed the first S3 deployment. Named dollar-quote tags survive.
    /// </summary>
    [Fact]
    public void RolesScript_HasNoDoubledDollarSign_BecauseTheJobEnvironmentWouldCollapseIt()
    {
        File.ReadAllText(Path.Combine(RepositoryRoot(), "infra", "dbinit", "roles.sql")).ShouldNotContain("$$");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ApplicationRole_HasDataRightsOnly_AndTablesBelongToTheOwnerRole()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var (migratorLogin, appLogin) = ($"migrator_{suffix}", $"app_{suffix}");
        const string password = "role-test-password";

        var adminConnectionString = await postgres.CreateDatabaseAsync();
        var database = new NpgsqlConnectionStringBuilder(adminConnectionString).Database!;
        await postgres.RunScriptAsync(database, $"CREATE ROLE {migratorLogin} LOGIN PASSWORD '{password}'; CREATE ROLE {appLogin} LOGIN PASSWORD '{password}';");

        var roles = File.ReadAllText(Path.Combine(RepositoryRoot(), "infra", "dbinit", "roles.sql"));
        var variables = new Dictionary<string, string> { ["migrator"] = migratorLogin, ["app_role"] = appLogin };
        await postgres.RunScriptAsync(database, roles, variables);
        await postgres.RunScriptAsync(database, roles, variables); // idempotent: the pipeline runs it on every provision

        string[] args = [$"--ConnectionStrings:{InfrastructureHostBuilderExtensions.DatabaseName}={adminConnectionString}", $"--{MigrationRunner.RoleSetting}=mottainai_owner"];
        (await MigrationRunner.RunAsync(args)).ShouldBe(0);
        (await MigrationRunner.RunAsync(args)).ShouldBe(0);

        await using var app = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(adminConnectionString) { Username = appLogin, Password = password }.ConnectionString);
        await app.OpenAsync(TestContext.Current.CancellationToken);

        // Everything is owned by the owner role, so the application is never exempt from a future row-level security policy.
        (await ScalarAsync<string>(app, "SELECT tableowner FROM pg_tables WHERE tablename = 'transactions'")).ShouldBe("mottainai_owner");
        (await ScalarAsync<string>(app, "SELECT tableowner FROM pg_tables WHERE tablename = '__EFMigrationsHistory'")).ShouldBe("mottainai_owner");

        // Data manipulation works.
        var tenantId = Guid.CreateVersion7();
        await ExecuteAsync(app, $"INSERT INTO tenants (id, name, created_at) VALUES ('{tenantId}', 'roles', now())");
        await ExecuteAsync(app, $"UPDATE tenants SET name = 'roles 2' WHERE id = '{tenantId}'");
        await ExecuteAsync(app, $"INSERT INTO audit_log (id, tenant_id, action, at) VALUES ('{Guid.CreateVersion7()}', '{tenantId}', 'test', now())");
        (await ScalarAsync<long>(app, "SELECT count(*) FROM audit_log")).ShouldBe(1);
        (await ScalarAsync<long>(app, "SELECT count(*) FROM mcc_map")).ShouldBeGreaterThan(100);
        await ExecuteAsync(app, $"INSERT INTO classification_rules (id, tenant_id, priority, conditions, actions, is_system, is_active) VALUES ('{Guid.CreateVersion7()}', '{tenantId}', 1, '{{}}', '{{}}', false, true)");
        await ExecuteAsync(app, $"DELETE FROM classification_rules WHERE tenant_id = '{tenantId}'");

        // The previous revision inserts categories without a path: the trigger of the S8 migration fills it, and the ltree extension came from roles.sql.
        (await ScalarAsync<long>(app, "SELECT count(*) FROM pg_extension WHERE extname = 'ltree'")).ShouldBe(1);
        var rootId = Guid.CreateVersion7();
        var childId = Guid.CreateVersion7();
        await ExecuteAsync(app, $"INSERT INTO categories (id, tenant_id, key, name, kind, sort_order, is_active) VALUES ('{rootId}', '{tenantId}', 'r', 'Root', 'Expense', 0, true)");
        await ExecuteAsync(app, $"INSERT INTO categories (id, tenant_id, parent_id, key, name, kind, sort_order, is_active) VALUES ('{childId}', '{tenantId}', '{rootId}', 'r.c', 'Child', 'Expense', 0, true)");
        (await ScalarAsync<string>(app, $"SELECT path::text FROM categories WHERE id = '{childId}'")).ShouldBe($"{rootId:N}.{childId:N}");

        // No DDL, no ownership, no migration history, no change to reference data, an append-only audit trail.
        await ShouldBeDeniedAsync(app, "CREATE TABLE should_not_exist (a int)");
        await ShouldBeDeniedAsync(app, "DROP TABLE tenants");
        await ShouldBeDeniedAsync(app, "ALTER TABLE tenants ADD COLUMN x int");
        await ShouldBeDeniedAsync(app, "TRUNCATE tenants");
        await ShouldBeDeniedAsync(app, "SELECT * FROM \"__EFMigrationsHistory\"");
        await ShouldBeDeniedAsync(app, "INSERT INTO mcc_map (mcc_from, mcc_to, category_key) VALUES (1, 2, 'x')");
        await ShouldBeDeniedAsync(app, "UPDATE mcc_map SET category_key = 'x'");
        await ShouldBeDeniedAsync(app, "DELETE FROM mcc_map");
        await ShouldBeDeniedAsync(app, "UPDATE audit_log SET action = 'edited'");
        await ShouldBeDeniedAsync(app, "DELETE FROM audit_log");
        await ShouldBeDeniedAsync(app, "SET ROLE mottainai_owner");
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Mottainai.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private static async Task<T> ScalarAsync<T>(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task ShouldBeDeniedAsync(NpgsqlConnection connection, string sql)
    {
        var exception = await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(connection, sql), sql);

        exception.SqlState.ShouldBe(AccessDenied, sql);
    }
}

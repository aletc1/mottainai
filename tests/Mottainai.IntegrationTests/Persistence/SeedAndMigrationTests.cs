using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.Tenants;
using Mottainai.Web.Domain.Categories;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Infrastructure.Persistence;
using Mottainai.Web.Infrastructure.Persistence.Seeds;

namespace Mottainai.IntegrationTests.Persistence;

[Collection(PostgresCollectionDefinition.Name)]
public class SeedAndMigrationTests(PostgresFixture postgres) : TwoFamiliesTestBase(postgres)
{
    private static readonly int TemplateSize = CategoryTemplate.Keys.Count();

    [Fact]
    [Trait("Category", "Integration")]
    public async Task MccSeed_IsIdempotent()
    {
        await using var db = Database.NewContext();

        var first = await MccSeeder.ApplyAsync(db, TestContext.Current.CancellationToken);
        var second = await MccSeeder.ApplyAsync(db, TestContext.Current.CancellationToken);

        second.ShouldBe(first);
        (await db.MccMap.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(first);
        first.ShouldBeGreaterThan(100);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task MccSeed_RestoresChangedRows_AndRemovesExtraOnes()
    {
        await using var db = Database.NewContext();
        await MccSeeder.ApplyAsync(db, TestContext.Current.CancellationToken);
        var expected = await db.MccMap.CountAsync(TestContext.Current.CancellationToken);

        await Database.ExecuteAsync("UPDATE mcc_map SET category_key = 'tampered' WHERE mcc_from = 5411 AND mcc_to = 5411");
        await Database.ExecuteAsync("INSERT INTO mcc_map (mcc_from, mcc_to, category_key) VALUES (1, 2, 'extra')");
        await using var other = Database.NewContext();
        await MccSeeder.ApplyAsync(other, TestContext.Current.CancellationToken);

        (await Database.ScalarAsync<string>("SELECT category_key FROM mcc_map WHERE mcc_from = 5411 AND mcc_to = 5411")).ShouldBe("groceries.supermarket");
        (await Database.ScalarAsync<long>("SELECT count(*) FROM mcc_map")).ShouldBe(expected);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task CreateTenant_CopiesTheTemplate_IntoThatTenantOnly()
    {
        await using var db = Database.NewContext();
        var tenantId = await new CreateTenantHandler(db, Database.Tenancy).Handle(new CreateTenant("  Familia Nueva  "), TestContext.Current.CancellationToken);

        using var scope = Database.AsTenant(tenantId);
        await using var reader = Database.NewContext();
        var categories = await reader.Categories.ToListAsync(TestContext.Current.CancellationToken);

        (await reader.Tenants.SingleAsync(TestContext.Current.CancellationToken)).Name.ShouldBe("Familia Nueva");
        categories.Count.ShouldBe(TemplateSize);
        categories.Select(c => c.Key).ShouldBe(CategoryTemplate.Keys, ignoreOrder: true);
        categories.ShouldAllBe(c => c.TenantId == tenantId);

        var taxes = categories.Single(c => c.Key == "taxes");
        taxes.ParentId.ShouldBeNull();
        taxes.Nature.ShouldBe(CategoryNature.Fixed);
        categories.Where(c => c.ParentId == taxes.Id).Select(c => c.Name).ShouldBe(["IBI", "IVTM (impuesto de circulación)", "Tasas municipales", "IRPF / AEAT", "Otros impuestos"], ignoreOrder: true);
        categories.Single(c => c.Key == "internal_transfer").Kind.ShouldBe(CategoryKind.Transfer);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task CreateTenant_GivesEachTenantItsOwnEditableCopy()
    {
        await using var db = Database.NewContext();
        var first = await new CreateTenantHandler(db, Database.Tenancy).Handle(new CreateTenant("Primera"), TestContext.Current.CancellationToken);
        await using var db2 = Database.NewContext();
        var second = await new CreateTenantHandler(db2, Database.Tenancy).Handle(new CreateTenant("Segunda"), TestContext.Current.CancellationToken);

        using (Database.AsTenant(first))
        {
            await using var edit = Database.NewContext();
            (await edit.Categories.SingleAsync(c => c.Key == "leisure", TestContext.Current.CancellationToken)).Name = "Diversión";
            await edit.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using (Database.AsTenant(second))
        {
            await using var read = Database.NewContext();
            (await read.Categories.SingleAsync(c => c.Key == "leisure", TestContext.Current.CancellationToken)).Name.ShouldBe("Ocio");
        }

        // The seeded families of the base fixture are untouched.
        using (Database.AsTenant(A.TenantId))
        {
            await using var read = Database.NewContext();
            (await read.Categories.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(2);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task CreateTenant_WithABlankName_Throws()
    {
        await using var db = Database.NewContext();

        await Should.ThrowAsync<ArgumentException>(async () => await new CreateTenantHandler(db, Database.Tenancy).Handle(new CreateTenant(" "), TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task MigrateVerb_CreatesTheSchemaAndSeedsOnAnEmptyDatabase_AndCanRunAgain()
    {
        var connectionString = await Postgres.CreateDatabaseAsync();
        string[] args = [$"--ConnectionStrings:{Mottainai.Web.Infrastructure.InfrastructureHostBuilderExtensions.DatabaseName}={connectionString}"];

        (await MigrationRunner.RunAsync(args)).ShouldBe(0);
        (await MigrationRunner.RunAsync(args)).ShouldBe(0);

        await using var connection = new Npgsql.NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """SELECT (SELECT count(*) FROM mcc_map), (SELECT count(*) FROM "__EFMigrationsHistory")""";
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        (await reader.ReadAsync(TestContext.Current.CancellationToken)).ShouldBeTrue();
        reader.GetInt64(0).ShouldBeGreaterThan(100);
        // One history row per migration; running twice must not add any.
        reader.GetInt64(1).ShouldBe(typeof(Mottainai.Web.Infrastructure.Persistence.MottainaiDbContext).Assembly.GetTypes().Count(t => t.IsDefined(typeof(Microsoft.EntityFrameworkCore.Migrations.MigrationAttribute), false)));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task MigrateVerb_FailsWithANonZeroExitCode_WhenTheDatabaseIsUnreachable()
    {
        string[] args = [$"--ConnectionStrings:{Mottainai.Web.Infrastructure.InfrastructureHostBuilderExtensions.DatabaseName}={MottainaiWebApplicationFactory.UnreachableConnectionString}"];

        (await MigrationRunner.RunAsync(args)).ShouldBe(1);
    }
}

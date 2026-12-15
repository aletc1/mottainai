using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Infrastructure.Identity;
using Mottainai.Web.Infrastructure.OAuth;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.IntegrationTests.Persistence;

public class TenantIsolationTests(PostgresFixture postgres) : TwoFamiliesTestBase(postgres)
{
    // Global reference data (the MCC map and the INV-1 market tables, ADR 0017), the sync windows (counts only) and the ASP.NET Identity tables are the only entities without a tenant. Anything else must be tenant-scoped.
    private static bool IsAllowlistedGlobal(Type type) =>
        type == typeof(MccRange) || type == typeof(SyncWindow) || type.Namespace == "Mottainai.Web.Domain.Market" || type == typeof(ApplicationUser) || type == typeof(AuthSession) || type == typeof(PlatformAdmin)
        || type == typeof(OAuthConsentTicket) || type.Namespace?.StartsWith("OpenIddict.EntityFrameworkCore.Models", StringComparison.Ordinal) == true
        || type.Namespace?.StartsWith("Microsoft.AspNetCore.Identity", StringComparison.Ordinal) == true
        || type.Namespace?.StartsWith("Microsoft.AspNetCore.DataProtection", StringComparison.Ordinal) == true;

    private static IEnumerable<Type> TenantScopedTypes(MottainaiDbContext db) =>
        db.Model.GetEntityTypes().Select(t => t.ClrType).Where(t => typeof(ITenantScoped).IsAssignableFrom(t));

    [Fact]
    [Trait("Category", "Integration")]
    public void EveryEntityIsEitherTenantScoped_OrOnTheExplicitAllowlist()
    {
        using var db = Database.NewContext();

        var unclassified = db.Model.GetEntityTypes().Select(t => t.ClrType)
            .Where(t => !typeof(ITenantScoped).IsAssignableFrom(t) && t != typeof(Tenant) && !IsAllowlistedGlobal(t))
            .Select(t => t.Name)
            .ToList();

        unclassified.ShouldBeEmpty();
        TenantScopedTypes(db).Count().ShouldBe(23);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EveryBusinessTableInTheDatabaseHasAnonNullTenantId()
    {
        var tablesWithoutTenantId = await TablesAsync("""
            SELECT table_name FROM information_schema.tables t
            WHERE table_schema = 'public' AND table_type = 'BASE TABLE'
              AND NOT EXISTS (SELECT 1 FROM information_schema.columns c
                              WHERE c.table_schema = 'public' AND c.table_name = t.table_name AND c.column_name = 'tenant_id' AND c.is_nullable = 'NO')
            ORDER BY table_name
            """);

        // tenants is the tenant itself; mcc_map and the market_* tables are global reference data; sync_windows is global and holds counts only; the rest belongs to EF Core and ASP.NET Identity.
        tablesWithoutTenantId.Where(t => !t.StartsWith("AspNet", StringComparison.Ordinal)).ShouldBe(["__EFMigrationsHistory", "asset_descriptions", "auth_sessions", "broker_catalog", "check_reference_rates", "check_runs", "company_profiles", "data_protection_keys", "filing_sections", "focus_changes", "funnel_evaluations", "funnel_metrics", "funnel_runs", "fx_rates", "index_memberships", "instrument_check_changes", "instrument_checks", "instrument_classifications", "instrument_risk_metrics", "instrument_screens", "instrument_symbols", "market_daily_bars", "market_dividend_stats", "market_dividends", "market_fundamental_snapshots", "market_fundamental_years", "market_instruments", "market_intraday_cache", "market_quotes", "market_refresh_runs", "market_source_health", "mcc_map", "oauth_applications", "oauth_authorizations", "oauth_consent_tickets", "oauth_scopes", "oauth_tokens", "official_companies", "official_filings", "official_reports", "official_source_state", "platform_admins", "sync_windows", "tenants"]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task UnderTenantA_EveryTenantScopedEntity_ReturnsOnlyTenantARows()
    {
        await AssertOnlyTenantRowsAsync(A.TenantId, B.TenantId);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task UnderTenantB_EveryTenantScopedEntity_ReturnsOnlyTenantBRows()
    {
        await AssertOnlyTenantRowsAsync(B.TenantId, A.TenantId);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task SystemScope_SeesBothTenants_ForEveryTenantScopedEntity()
    {
        using var scope = Database.AsSystem();
        await using var db = Database.NewContext();

        foreach (var type in TenantScopedTypes(db))
        {
            var ids = await DistinctTenantIdsAsync(db, type);

            ids.ShouldBe([A.TenantId, B.TenantId], ignoreOrder: true, customMessage: type.Name);
        }

        (await db.Tenants.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(2);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TenantRow_IsFilteredByItsOwnId()
    {
        using var scope = Database.AsTenant(A.TenantId);
        await using var db = Database.NewContext();

        (await db.Tenants.Select(t => t.Id).ToListAsync(TestContext.Current.CancellationToken)).ShouldBe([A.TenantId]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task OneContextInstanceFollowsTheScope_NotTheFirstTenantItSaw()
    {
        // EF caches the model once; the filter must be re-evaluated per query on the current scope.
        await using var db = Database.NewContext();

        using (Database.AsTenant(A.TenantId))
        {
            (await db.Categories.Select(c => c.TenantId).Distinct().ToListAsync(TestContext.Current.CancellationToken)).ShouldBe([A.TenantId]);
        }

        using (Database.AsTenant(B.TenantId))
        {
            (await db.Categories.Select(c => c.TenantId).Distinct().ToListAsync(TestContext.Current.CancellationToken)).ShouldBe([B.TenantId]);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task FindingAnotherTenantsRowByItsId_ReturnsNothing()
    {
        using var scope = Database.AsTenant(A.TenantId);
        await using var db = Database.NewContext();

        (await db.Transactions.AnyAsync(t => t.Id == B.TransactionId, TestContext.Current.CancellationToken)).ShouldBeFalse();
        (await db.BankAccounts.FindAsync([B.PersonalAccountId], TestContext.Current.CancellationToken)).ShouldBeNull();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Find_ReturnsAnAlreadyTrackedEntity_EvenAfterTheScopeChanged_SoAContextIsNeverReusedAcrossScopes()
    {
        // A documented limit (docs/decisions/0002-tenancy-model.md): the change tracker is not scoped, and Find does not apply the filter to
        // what it already tracks. Hence one DbContext per tenant unit of work.
        await using var db = Database.NewContext();
        using (Database.AsSystem())
        {
            await db.BankAccounts.SingleAsync(a => a.Id == B.PersonalAccountId, TestContext.Current.CancellationToken);
        }

        using (Database.AsTenant(A.TenantId))
        {
            (await db.BankAccounts.FindAsync([B.PersonalAccountId], TestContext.Current.CancellationToken)).ShouldNotBeNull();

            await using var fresh = Database.NewContext();
            (await fresh.BankAccounts.FindAsync([B.PersonalAccountId], TestContext.Current.CancellationToken)).ShouldBeNull();
        }
    }

    private async Task AssertOnlyTenantRowsAsync(Guid current, Guid other)
    {
        using var scope = Database.AsTenant(current);
        await using var db = Database.NewContext();

        foreach (var type in TenantScopedTypes(db))
        {
            var ids = await DistinctTenantIdsAsync(db, type);

            ids.ShouldBe([current], customMessage: $"{type.Name} must only return rows of the current tenant");
            ids.ShouldNotContain(other);
        }
    }

    private static async Task<List<Guid>> DistinctTenantIdsAsync(MottainaiDbContext db, Type type)
    {
        var method = typeof(TenantIsolationTests).GetMethod(nameof(DistinctTenantIds), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        return await (Task<List<Guid>>)method.MakeGenericMethod(type).Invoke(null, [db])!;
    }

    private static Task<List<Guid>> DistinctTenantIds<T>(MottainaiDbContext db)
        where T : class =>
        db.Set<T>().Select(e => EF.Property<Guid>(e, "TenantId")).Distinct().ToListAsync(TestContext.Current.CancellationToken);

    private async Task<List<string>> TablesAsync(string sql)
    {
        var tables = new List<string>();
        await using var db = Database.NewContext();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = sql; // nosemgrep: csharp.lang.security.sqli.csharp-sqli.csharp-sqli (test helper: the SQL is written in the test source, never user input)
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }
}

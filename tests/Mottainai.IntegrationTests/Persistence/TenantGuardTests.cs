using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Persistence;

[Collection(PostgresCollectionDefinition.Name)]
public class TenantGuardTests(PostgresFixture postgres) : TwoFamiliesTestBase(postgres)
{
    private static Category NewCategory(Guid tenantId, string key = "new-category") =>
        new() { TenantId = tenantId, Key = key, Name = "Nueva", Kind = CategoryKind.Expense };

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Insert_ForAnotherTenant_Throws()
    {
        using var scope = Database.AsTenant(A.TenantId);
        await using var db = Database.NewContext();
        db.Categories.Add(NewCategory(B.TenantId));

        await Should.ThrowAsync<TenantViolationException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Insert_WithoutATenantId_IsStampedWithTheCurrentTenant()
    {
        using var scope = Database.AsTenant(A.TenantId);
        await using var db = Database.NewContext();
        var category = NewCategory(Guid.Empty);
        db.Categories.Add(category);

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        category.TenantId.ShouldBe(A.TenantId);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Update_OfAnotherTenantsEntity_Throws()
    {
        await using var db = Database.NewContext();
        Category foreign;
        using (Database.AsSystem())
        {
            foreign = await db.Categories.FirstAsync(c => c.TenantId == B.TenantId, TestContext.Current.CancellationToken);
        }

        using var scope = Database.AsTenant(A.TenantId);
        foreign.Name = "hijacked";

        await Should.ThrowAsync<TenantViolationException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Delete_OfAnotherTenantsEntity_Throws()
    {
        await using var db = Database.NewContext();
        SyncRun foreign;
        using (Database.AsSystem())
        {
            foreign = await db.SyncRuns.FirstAsync(r => r.TenantId == B.TenantId, TestContext.Current.CancellationToken);
        }

        using var scope = Database.AsTenant(A.TenantId);
        db.SyncRuns.Remove(foreign);

        await Should.ThrowAsync<TenantViolationException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ChangingTheTenantIdOfAnOwnEntity_Throws()
    {
        using var scope = Database.AsTenant(A.TenantId);
        await using var db = Database.NewContext();
        // An entity with no alternate key on (tenant_id, id): for one that has it, EF itself refuses to change the key before the guard is reached.
        var entry = await db.AuditLog.FirstAsync(TestContext.Current.CancellationToken);
        entry.TenantId = B.TenantId;

        await Should.ThrowAsync<TenantViolationException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task WritingAnotherTenantsRow_ThroughTheTenantEntity_Throws()
    {
        await using var db = Database.NewContext();
        Tenant other;
        using (Database.AsSystem())
        {
            other = await db.Tenants.SingleAsync(t => t.Id == B.TenantId, TestContext.Current.CancellationToken);
        }

        using var scope = Database.AsTenant(A.TenantId);
        other.Name = "renamed";

        await Should.ThrowAsync<TenantViolationException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task SystemScope_RequiresTheTenantToBeNamed()
    {
        using var scope = Database.AsSystem();
        await using var db = Database.NewContext();
        db.Categories.Add(NewCategory(Guid.Empty));

        await Should.ThrowAsync<TenantViolationException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task SystemScope_CanWriteToANamedTenant()
    {
        using var scope = Database.AsSystem();
        await using var db = Database.NewContext();
        db.Categories.Add(NewCategory(B.TenantId, "system-written"));

        (await db.SaveChangesAsync(TestContext.Current.CancellationToken)).ShouldBe(1);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Update_StampsUpdatedAt_AndKeepsCreatedAt()
    {
        using var scope = Database.AsTenant(A.TenantId);
        await using var db = Database.NewContext();
        var account = await db.BankAccounts.FirstAsync(a => a.Id == A.PersonalAccountId, TestContext.Current.CancellationToken);
        var created = account.CreatedAt;
        await Task.Delay(20, TestContext.Current.CancellationToken);

        account.DisplayName = "renamed";
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        account.CreatedAt.ShouldBe(created);
        account.UpdatedAt.ShouldBeGreaterThan(created);
    }
}

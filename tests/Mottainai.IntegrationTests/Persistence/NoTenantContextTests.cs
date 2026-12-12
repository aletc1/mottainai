using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;

namespace Mottainai.IntegrationTests.Persistence;

/// <summary>It must be impossible to reach tenant data without either a tenant context or the explicit system scope.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class NoTenantContextTests(PostgresFixture postgres) : TwoFamiliesTestBase(postgres)
{
    [Fact]
    [Trait("Category", "Integration")]
    public async Task Query_WithoutAScope_ThrowsInsteadOfReturningNothing()
    {
        await using var db = Database.NewContext();

        await Should.ThrowAsync<TenantContextMissingException>(() => db.Transactions.ToListAsync(TestContext.Current.CancellationToken));
        await Should.ThrowAsync<TenantContextMissingException>(() => db.Tenants.ToListAsync(TestContext.Current.CancellationToken));
        await Should.ThrowAsync<TenantContextMissingException>(() => db.BankAccountHolders.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Save_WithoutAScope_Throws()
    {
        await using var db = Database.NewContext();
        db.Categories.Add(new Category { TenantId = A.TenantId, Key = "x", Name = "x", Kind = CategoryKind.Expense });

        await Should.ThrowAsync<TenantContextMissingException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task LeavingAScope_RestoresThePreviousOne()
    {
        await using var db = Database.NewContext();

        using (Database.AsSystem())
        {
            (await db.Tenants.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(2);
        }

        await Should.ThrowAsync<TenantContextMissingException>(() => db.Tenants.CountAsync(TestContext.Current.CancellationToken));

        using (Database.AsTenant(A.TenantId))
        {
            using (Database.AsSystem())
            {
                (await db.Tenants.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(2);
            }

            (await db.Tenants.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(1);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ConcurrentFlows_EachSeeTheirOwnScope()
    {
        async Task<List<Guid>> TenantsSeenAsync(Guid tenantId)
        {
            using var scope = Database.AsTenant(tenantId);
            await Task.Yield();
            await using var db = Database.NewContext();
            return await db.Categories.Select(c => c.TenantId).Distinct().ToListAsync(TestContext.Current.CancellationToken);
        }

        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => TenantsSeenAsync(i % 2 == 0 ? A.TenantId : B.TenantId)));

        results.Where((_, i) => i % 2 == 0).ShouldAllBe(ids => ids.SequenceEqual(new[] { A.TenantId }));
        results.Where((_, i) => i % 2 == 1).ShouldAllBe(ids => ids.SequenceEqual(new[] { B.TenantId }));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void ATenantScope_NeedsATenantId()
    {
        Should.Throw<ArgumentException>(() => Database.AsTenant(Guid.Empty));
        Should.Throw<ArgumentException>(() => ((ITenantScopeFactory)Database.Tenancy).BeginSystemScope(" "));
    }
}

using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Infrastructure.Persistence;

namespace Mottainai.IntegrationTests.Persistence;

/// <summary>
/// Cross-tenant references must be impossible in the database itself. These writes use the system scope with an explicit tenant, which the
/// SaveChanges guard allows, so what rejects them here is PostgreSQL (SQLSTATE 23503, foreign key violation).
/// </summary>
[Collection(PostgresCollectionDefinition.Name)]
public class CompositeForeignKeyTests(PostgresFixture postgres) : TwoFamiliesTestBase(postgres)
{
    private const string ForeignKeyViolation = "23503";

    private async Task AssertRejectedAsync(Action<MottainaiDbContext> add, string sqlState = ForeignKeyViolation)
    {
        using var scope = Database.AsSystem();
        await using var db = Database.NewContext();
        add(db);

        await ShouldFailInDatabaseAsync(() => db.SaveChangesAsync(TestContext.Current.CancellationToken), sqlState);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public Task Transaction_OfTenantA_CannotPointAtAnAccountOfTenantB() =>
        AssertRejectedAsync(db => db.Transactions.Add(TenantTestData.NewTransaction(B.PersonalAccountId, "x-1", -1m, new DateOnly(2026, 12, 2)).WithTenant(A.TenantId)));

    [Fact]
    [Trait("Category", "Integration")]
    public Task Transaction_OfTenantA_CannotPointAtACategoryOfTenantB() =>
        AssertRejectedAsync(db =>
        {
            var transaction = TenantTestData.NewTransaction(A.PersonalAccountId, "x-2", -1m, new DateOnly(2026, 12, 2)).WithTenant(A.TenantId);
            transaction.CategoryId = B.CategoryId;
            db.Transactions.Add(transaction);
        });

    [Fact]
    [Trait("Category", "Integration")]
    public Task Transaction_OfTenantA_CannotBePairedWithATransactionOfTenantB() =>
        AssertRejectedAsync(db =>
        {
            var transaction = TenantTestData.NewTransaction(A.PersonalAccountId, "x-3", -1m, new DateOnly(2026, 12, 2)).WithTenant(A.TenantId);
            transaction.TransferPairId = B.TransactionId;
            db.Transactions.Add(transaction);
        });

    [Fact]
    [Trait("Category", "Integration")]
    public Task AccountHolder_CannotBeAUserWhoIsAMemberOfAnotherTenant() =>
        AssertRejectedAsync(db => db.BankAccountHolders.Add(new BankAccountHolder { TenantId = A.TenantId, BankAccountId = A.PersonalAccountId, UserId = B.MemberUserId, Share = 0.5m }));

    [Fact]
    [Trait("Category", "Integration")]
    public Task AccountHolder_CannotBelongToAnAccountOfAnotherTenant() =>
        AssertRejectedAsync(db => db.BankAccountHolders.Add(new BankAccountHolder { TenantId = A.TenantId, BankAccountId = B.PersonalAccountId, UserId = A.MemberUserId, Share = 0.5m }));

    [Fact]
    [Trait("Category", "Integration")]
    public Task BankAccount_CannotUseAConnectionOfAnotherTenant() =>
        AssertRejectedAsync(db => db.BankAccounts.Add(TenantTestData.NewAccount(B.BankConnectionId, "hash-cross").WithTenant(A.TenantId)));

    [Fact]
    [Trait("Category", "Integration")]
    public Task BankConnection_CannotUseAConnectorOfAnotherTenant() =>
        AssertRejectedAsync(db => db.BankConnections.Add(new BankConnection { TenantId = A.TenantId, EbApplicationId = B.EbApplicationId, OwnerUserId = A.OwnerUserId, AspspName = "x", AspspCountry = "ES" }));

    [Fact]
    [Trait("Category", "Integration")]
    public Task Connector_CannotBeOwnedByAUserOfAnotherTenant() =>
        AssertRejectedAsync(db => db.EbApplications.Add(new EbApplication { TenantId = A.TenantId, OwnerUserId = B.OwnerUserId, EbAppId = "cross", DisplayName = "x" }));

    [Fact]
    [Trait("Category", "Integration")]
    public Task Category_CannotHaveAParentOfAnotherTenant() =>
        AssertRejectedAsync(db => db.Categories.Add(new Category { TenantId = A.TenantId, ParentId = B.CategoryId, Key = "cross", Name = "x", Kind = CategoryKind.Expense }));

    [Fact]
    [Trait("Category", "Integration")]
    public Task SyncRun_CannotLogAConnectionOfAnotherTenant() =>
        AssertRejectedAsync(db => db.SyncRuns.Add(new SyncRun { TenantId = A.TenantId, BankConnectionId = B.BankConnectionId, Trigger = SyncTrigger.Manual, StartedAt = DateTimeOffset.UtcNow, Status = SyncRunStatus.Running }));

    [Fact]
    [Trait("Category", "Integration")]
    public Task ConnectionAccountLink_CannotJoinAConnectionOfOneTenantToAnAccountOfAnother() =>
        AssertRejectedAsync(db => db.BankConnectionAccounts.Add(new BankConnectionAccount { TenantId = A.TenantId, BankConnectionId = A.BankConnectionId, BankAccountId = B.PersonalAccountId, EbAccountUid = "cross" }));

    [Fact]
    [Trait("Category", "Integration")]
    public Task BankAuthorisation_CannotUseAConnectorOfAnotherTenant() =>
        AssertRejectedAsync(db => db.BankAuthorisations.Add(NewAuthorisation(A.TenantId, A.OwnerUserId, B.EbApplicationId)));

    [Fact]
    [Trait("Category", "Integration")]
    public Task BankAuthorisation_CannotBeBoundToAUserOfAnotherTenant() =>
        AssertRejectedAsync(db => db.BankAuthorisations.Add(NewAuthorisation(A.TenantId, B.OwnerUserId, A.EbApplicationId)));

    [Fact]
    [Trait("Category", "Integration")]
    public Task SyncRunAccount_CannotPointAtARunOrAnAccountOfAnotherTenant() =>
        AssertRejectedAsync(db => db.SyncRunAccounts.Add(new SyncRunAccount { TenantId = A.TenantId, SyncRunId = B.SyncRunId, BankAccountId = A.PersonalAccountId, StartedAt = DateTimeOffset.UtcNow }));

    [Fact]
    [Trait("Category", "Integration")]
    public Task Tag_CannotHaveAParentOfAnotherTenant() =>
        AssertRejectedAsync(db => db.Tags.Add(new Tag { TenantId = A.TenantId, ParentId = B.TagId, Name = "cross" }.WithPath()));

    [Fact]
    [Trait("Category", "Integration")]
    public Task TransactionTag_CannotUseATagOrATransactionOfAnotherTenant() =>
        AssertRejectedAsync(db =>
        {
            db.TransactionTags.Add(new TransactionTag { TenantId = A.TenantId, TransactionId = A.TransactionId, TagId = B.TagId, Source = TagSource.Manual, CreatedAt = DateTimeOffset.UtcNow });
        });

    [Fact]
    [Trait("Category", "Integration")]
    public Task TransactionTag_CannotPointAtARuleOrAChangeSetOfAnotherTenant() =>
        AssertRejectedAsync(db =>
        {
            var tag = new Tag { TenantId = A.TenantId, Name = "own" }.WithPath();
            db.Tags.Add(tag);
            db.TransactionTags.Add(new TransactionTag { TenantId = A.TenantId, TransactionId = A.TransactionId, TagId = tag.Id, Source = TagSource.Rule, RuleId = B.RuleId, CreatedAt = DateTimeOffset.UtcNow });
        });

    [Fact]
    [Trait("Category", "Integration")]
    public Task ChangeSetItem_CannotHoldATransactionOrBelongToAChangeSetOfAnotherTenant() =>
        AssertRejectedAsync(db => db.ChangeSetItems.Add(new ChangeSetItem { TenantId = A.TenantId, ChangeSetId = A.ChangeSetId, TransactionId = B.TransactionId, Before = "{}", After = "{}" }));

    [Fact]
    [Trait("Category", "Integration")]
    public Task ChangeSet_CannotReferenceARuleOrASyncRunOfAnotherTenant() =>
        AssertRejectedAsync(db => db.ChangeSets.Add(new ChangeSet { TenantId = A.TenantId, Status = ChangeSetStatus.Draft, Origin = ChangeOrigin.Ui, Kind = ChangeSetKind.Reclassify, RuleId = B.RuleId, Summary = "{}", CreatedAt = DateTimeOffset.UtcNow }));

    [Fact]
    [Trait("Category", "Integration")]
    public Task Transaction_CannotPointAtARuleOrAChangeSetOfAnotherTenant() =>
        AssertRejectedAsync(db =>
        {
            var transaction = TenantTestData.NewTransaction(A.PersonalAccountId, "x-4", -1m, new DateOnly(2026, 12, 2)).WithTenant(A.TenantId);
            transaction.ChangeSetId = B.ChangeSetId;
            db.Transactions.Add(transaction);
        });

    [Fact]
    [Trait("Category", "Integration")]
    public Task RuleVersion_CannotBelongToARuleOfAnotherTenant() =>
        AssertRejectedAsync(db => db.ClassificationRuleVersions.Add(new ClassificationRuleVersion { TenantId = A.TenantId, RuleId = B.RuleId, Version = 9, Name = "x", Conditions = "{}", Actions = "{}", CreatedAt = DateTimeOffset.UtcNow }));

    [Fact]
    [Trait("Category", "Integration")]
    public Task CardRow_CannotBelongToACardOfAnotherTenant() =>
        AssertRejectedAsync(db => db.DashboardCardRows.Add(new DashboardCardRow { TenantId = A.TenantId, CardId = B.CardId, Label = "x", CategoryId = A.CategoryId }));

    [Fact]
    [Trait("Category", "Integration")]
    public Task CardRow_CannotFilterByACategoryOrATagOfAnotherTenant() =>
        Task.WhenAll(
            AssertRejectedAsync(db => db.DashboardCardRows.Add(new DashboardCardRow { TenantId = A.TenantId, CardId = A.CardId, Label = "x", CategoryId = B.CategoryId })),
            AssertRejectedAsync(db => db.DashboardCardRows.Add(new DashboardCardRow { TenantId = A.TenantId, CardId = A.CardId, Label = "x", TagId = B.TagId })));

    [Fact]
    [Trait("Category", "Integration")]
    public Task CardRow_NeedsACategoryOrATag() =>
        AssertRejectedAsync(db => db.DashboardCardRows.Add(new DashboardCardRow { TenantId = A.TenantId, CardId = A.CardId, Label = "x" }), "23514");

    [Fact]
    [Trait("Category", "Integration")]
    public Task SiblingCategories_CannotShareAName_EvenAtTheRoot() =>
        AssertRejectedAsync(db => db.Categories.Add(new Category { TenantId = A.TenantId, Name = "Vivienda", Kind = CategoryKind.Expense }.WithPath()), "23505");

    private static BankAuthorisation NewAuthorisation(Guid tenantId, Guid userId, Guid applicationId) =>
        new()
        {
            TenantId = tenantId,
            UserId = userId,
            EbApplicationId = applicationId,
            AspspName = "x",
            AspspCountry = "ES",
            PsuType = "personal",
            StateHash = System.Security.Cryptography.SHA256.HashData(Guid.NewGuid().ToByteArray()),
            ValidUntil = DateTimeOffset.UtcNow.AddDays(1),
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(15),
        };

    [Fact]
    [Trait("Category", "Integration")]
    public Task Row_CannotNameATenantThatDoesNotExist() =>
        AssertRejectedAsync(db => db.ClassificationRules.Add(new ClassificationRule { TenantId = Guid.CreateVersion7(), Conditions = "{}", Actions = "{}" }));

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ClearingTheOptionalCategoryAndPair_DoesNotTouchTheTenantId()
    {
        using var scope = Database.AsTenant(A.TenantId);
        await using var db = Database.NewContext();
        var other = TenantTestData.NewTransaction(A.PersonalAccountId, "pair", 42.50m, new DateOnly(2026, 12, 1));
        db.Transactions.Add(other);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var transaction = await db.Transactions.SingleAsync(t => t.Id == A.TransactionId, TestContext.Current.CancellationToken);
        transaction.TransferPairId = other.Id;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        transaction.CategoryId = null;
        transaction.TransferPairId = null;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await using var reread = Database.NewContext();
        var saved = await reread.Transactions.SingleAsync(t => t.Id == A.TransactionId, TestContext.Current.CancellationToken);
        saved.TenantId.ShouldBe(A.TenantId);
        saved.CategoryId.ShouldBeNull();
        saved.TransferPairId.ShouldBeNull();
    }
}

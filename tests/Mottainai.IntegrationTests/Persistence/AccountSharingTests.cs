using Microsoft.EntityFrameworkCore;
using Mottainai.IntegrationTests.Fixtures;
using Mottainai.Web.Application.Commands.BankAccounts;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.ValueObjects;

namespace Mottainai.IntegrationTests.Persistence;

/// <summary>The same income or expense must not count twice across family members.</summary>
[Collection(PostgresCollectionDefinition.Name)]
public class AccountSharingTests(PostgresFixture postgres) : TwoFamiliesTestBase(postgres)
{
    private static readonly DateOnly Day = new(2026, 10, 15);

    private async Task AddAsync(Guid accountId, string reference, decimal amount, MovementType type)
    {
        using var scope = Database.AsTenant(A.TenantId);
        await using var db = Database.NewContext();
        var transaction = TenantTestData.NewTransaction(accountId, reference, amount, Day, reference);
        transaction.MovementType = type;
        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Family view: every account of the tenant, counted once. Person view: each account's amounts times that person's share.</summary>
    private async Task<(decimal Family, decimal Owner, decimal Member)> TotalsAsync(MovementType type)
    {
        using var scope = Database.AsTenant(A.TenantId);
        await using var db = Database.NewContext();

        var family = (await db.Transactions.Where(t => t.MovementType == type && t.BookingDate == Day).Select(t => t.Amount.Amount).ToListAsync(TestContext.Current.CancellationToken)).Sum();
        var perHolder = await (
            from t in db.Transactions
            join h in db.BankAccountHolders on t.BankAccountId equals h.BankAccountId
            where t.MovementType == type && t.BookingDate == Day
            select new { h.UserId, t.Amount.Amount, h.Share }).ToListAsync(TestContext.Current.CancellationToken);

        decimal Person(Guid userId) => perHolder.Where(x => x.UserId == userId).Sum(x => x.Amount * x.Share);

        return (family, Person(A.OwnerUserId), Person(A.MemberUserId));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task ExpensesOfAJointAccount_AreSplitByShare_SoPersonTotalsAddUpToTheFamilyTotal()
    {
        await AddAsync(A.PersonalAccountId, "own-expense", -100m, MovementType.Expense); // owner only
        await AddAsync(A.JointAccountId, "joint-expense", -200m, MovementType.Expense); // 50 % each

        var (family, owner, member) = await TotalsAsync(MovementType.Expense);

        family.ShouldBe(-300m);
        owner.ShouldBe(-200m);
        member.ShouldBe(-100m);
        (owner + member).ShouldBe(family);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task IncomeOfAJointAccount_IsNotCountedForEachHolder()
    {
        await AddAsync(A.JointAccountId, "joint-income", 1000m, MovementType.Income);

        var (family, owner, member) = await TotalsAsync(MovementType.Income);

        family.ShouldBe(1000m);
        (owner + member).ShouldBe(1000m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AnUnevenSplit_StillAddsUpExactly()
    {
        await Handle(A.JointAccountId, (A.OwnerUserId, 0.3334m), (A.MemberUserId, 0.6666m));
        await AddAsync(A.JointAccountId, "uneven", -99.99m, MovementType.Expense);

        var (family, owner, member) = await TotalsAsync(MovementType.Expense);

        (owner + member).ShouldBe(family);
        family.ShouldBe(-99.99m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TransfersBetweenFamilyAccounts_AreNeitherIncomeNorExpense()
    {
        await AddAsync(A.PersonalAccountId, "transfer-out", -500m, MovementType.InternalTransfer);
        await AddAsync(A.JointAccountId, "transfer-in", 500m, MovementType.InternalTransfer);
        await AddAsync(A.PersonalAccountId, "real-expense", -40m, MovementType.Expense);

        var expenses = await TotalsAsync(MovementType.Expense);
        var income = await TotalsAsync(MovementType.Income);

        expenses.Family.ShouldBe(-40m);
        income.Family.ShouldBe(0m);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task EveryAccountOfTheSeededFamilies_HasSharesThatSumToOne()
    {
        (await Database.ScalarAsync<long>("SELECT count(*) FROM (SELECT bank_account_id FROM bank_account_holders GROUP BY tenant_id, bank_account_id HAVING sum(share) <> 1) x"))
            .ShouldBe(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task SetAccountHolders_ReplacesTheHolders()
    {
        await Handle(A.JointAccountId, (A.MemberUserId, 1m));

        using var scope = Database.AsTenant(A.TenantId);
        await using var db = Database.NewContext();
        var holders = await db.BankAccountHolders.Where(h => h.BankAccountId == A.JointAccountId).ToListAsync(TestContext.Current.CancellationToken);

        holders.Select(h => (h.UserId, h.Share)).ShouldBe([(A.MemberUserId, 1m)]);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task SetAccountHolders_RejectsSharesThatDoNotSumToOne_AndKeepsTheOldOnes()
    {
        await Should.ThrowAsync<ArgumentException>(() => Handle(A.JointAccountId, (A.OwnerUserId, 0.5m), (A.MemberUserId, 0.4m)));

        using var scope = Database.AsTenant(A.TenantId);
        await using var db = Database.NewContext();
        (await db.BankAccountHolders.CountAsync(h => h.BankAccountId == A.JointAccountId, TestContext.Current.CancellationToken)).ShouldBe(2);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task SetAccountHolders_RejectsAHolderWhoIsNotAMemberOfTheTenant()
    {
        await Should.ThrowAsync<ArgumentException>(() => Handle(A.PersonalAccountId, (B.OwnerUserId, 1m)));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task SetAccountHolders_DoesNotFindAnAccountOfAnotherTenant()
    {
        await Should.ThrowAsync<KeyNotFoundException>(() => Handle(B.PersonalAccountId, (A.OwnerUserId, 1m)));
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSameAccount_CannotBeRegisteredTwiceInATenant_ByIdentificationHashOrIban()
    {
        using (Database.AsTenant(A.TenantId))
        {
            await using var db = Database.NewContext();
            db.BankAccounts.Add(TenantTestData.NewAccount(A.BankConnectionId, "hash-personal-family-a"));
            await ShouldFailInDatabaseAsync(() => db.SaveChangesAsync(TestContext.Current.CancellationToken), "23505");
        }

        var ibanHash = new IbanHash(new byte[32].Select((_, i) => (byte)i).ToArray());
        using (Database.AsTenant(A.TenantId))
        {
            await using var db = Database.NewContext();
            db.BankAccounts.Add(TenantTestData.NewAccount(A.BankConnectionId, "hash-x1", ibanHash: ibanHash));
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using (Database.AsTenant(A.TenantId))
        {
            await using var db = Database.NewContext();
            db.BankAccounts.Add(TenantTestData.NewAccount(A.BankConnectionId, "hash-x2", ibanHash: ibanHash));
            await ShouldFailInDatabaseAsync(() => db.SaveChangesAsync(TestContext.Current.CancellationToken), "23505");
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task TheSameIdentificationHashOrIban_IsAllowedInAnotherTenant()
    {
        var ibanHash = new IbanHash(new byte[32].Select((_, i) => (byte)(i + 1)).ToArray());
        foreach (var family in new[] { A, B })
        {
            using var scope = Database.AsTenant(family.TenantId);
            await using var db = Database.NewContext();
            db.BankAccounts.Add(TenantTestData.NewAccount(family.BankConnectionId, "same-hash-everywhere", ibanHash: ibanHash));
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task AccountsWithoutAnIban_DoNotCollideOnTheIbanHashIndex()
    {
        using var scope = Database.AsTenant(A.TenantId);
        await using var db = Database.NewContext();
        db.BankAccounts.Add(TenantTestData.NewAccount(A.BankConnectionId, "card-1"));
        db.BankAccounts.Add(TenantTestData.NewAccount(A.BankConnectionId, "card-2"));

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task Handle(Guid accountId, params (Guid UserId, decimal Share)[] holders)
    {
        using var scope = Database.AsTenant(A.TenantId);
        await using var db = Database.NewContext();
        var handler = new SetAccountHoldersHandler(db);

        await handler.Handle(new SetAccountHolders(accountId, holders.Select(h => new HolderShare(h.UserId, h.Share)).ToList()), TestContext.Current.CancellationToken);
    }
}

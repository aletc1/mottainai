using Mottainai.Web.Application.Banking;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.Transactions;
using Mottainai.Web.Domain.ValueObjects;
using Mottainai.Web.Infrastructure.Identity;

namespace Mottainai.IntegrationTests.Fixtures;

/// <summary>Everything that identifies the rows of one family created by <see cref="TenantTestData"/>.</summary>
public sealed record Family(
    Guid TenantId,
    Guid OwnerUserId,
    Guid MemberUserId,
    Guid EbApplicationId,
    Guid BankConnectionId,
    Guid PersonalAccountId,
    Guid JointAccountId,
    Guid CategoryId,
    Guid TransactionId,
    Guid SyncRunId);

public static class TenantTestData
{
    public static readonly Currency Eur = Currency.Of("EUR");

    /// <summary>One row in every tenant-scoped table: two members, a connector, a connection, two accounts (one joint), holders, a balance, a transaction, categories, a rule, a sync run with its per-account row, connection-account links, a bank authorisation and an audit entry.</summary>
    public static async Task<Family> CreateFamilyAsync(TestDatabase database, string name)
    {
        var tenant = new Tenant { Name = name };
        var owner = NewUser($"{name}-owner");
        var member = NewUser($"{name}-member");

        using (database.AsSystem())
        {
            await using var db = database.NewContext();
            db.Users.AddRange(owner, member);
            db.Tenants.Add(tenant);
            await db.SaveChangesAsync();
        }

        using var scope = database.AsTenant(tenant.Id);
        await using var tenantDb = database.NewContext();

        tenantDb.TenantMembers.Add(new TenantMember { UserId = owner.Id, Role = MemberRole.Owner });
        tenantDb.TenantMembers.Add(new TenantMember { UserId = member.Id, Role = MemberRole.Member });
        await tenantDb.SaveChangesAsync();

        var application = new EbApplication { EbAppId = $"app-{name}", DisplayName = "Connector", OwnerUserId = owner.Id, AccountCapacity = 5, Status = EbApplicationStatus.Active };
        tenantDb.EbApplications.Add(application);
        await tenantDb.SaveChangesAsync();

        var connection = new BankConnection { EbApplicationId = application.Id, OwnerUserId = owner.Id, AspspName = "Fixture Bank", AspspCountry = "ES", Status = ConnectionStatus.Active };
        tenantDb.BankConnections.Add(connection);
        await tenantDb.SaveChangesAsync();

        var personal = NewAccount(connection.Id, $"hash-personal-{name}");
        var joint = NewAccount(connection.Id, $"hash-joint-{name}");
        tenantDb.BankAccounts.AddRange(personal, joint);
        await tenantDb.SaveChangesAsync();

        tenantDb.BankAccountHolders.Add(new BankAccountHolder { BankAccountId = personal.Id, UserId = owner.Id, Share = 1m });
        tenantDb.BankAccountHolders.Add(new BankAccountHolder { BankAccountId = joint.Id, UserId = owner.Id, Share = 0.5m });
        tenantDb.BankAccountHolders.Add(new BankAccountHolder { BankAccountId = joint.Id, UserId = member.Id, Share = 0.5m });
        tenantDb.Balances.Add(new Balance { BankAccountId = personal.Id, BalanceType = "ITAV", Amount = new Money(12452.09m, Eur), FetchedAt = DateTimeOffset.UtcNow });

        var parent = new Category { Key = "housing", Name = "Vivienda", Kind = CategoryKind.Expense, Nature = CategoryNature.Fixed };
        tenantDb.Categories.Add(parent);
        await tenantDb.SaveChangesAsync();
        var child = new Category { Key = "housing.rent", Name = "Alquiler", ParentId = parent.Id, Kind = CategoryKind.Expense, Nature = CategoryNature.Fixed };
        tenantDb.Categories.Add(child);
        await tenantDb.SaveChangesAsync();

        var transaction = NewTransaction(personal.Id, "ref-1", -42.50m, new DateOnly(2026, 12, 1));
        transaction.CategoryId = child.Id;
        tenantDb.Transactions.Add(transaction);
        tenantDb.ClassificationRules.Add(new ClassificationRule { Priority = 10, Conditions = "{}", Actions = "{}", IsSystem = true });
        var syncRun = new SyncRun { BankConnectionId = connection.Id, Trigger = SyncTrigger.Manual, StartedAt = DateTimeOffset.UtcNow, Status = SyncRunStatus.Succeeded };
        tenantDb.SyncRuns.Add(syncRun);
        tenantDb.AuditLog.Add(new AuditEntry { UserId = owner.Id, Action = "test", At = DateTimeOffset.UtcNow });
        tenantDb.Invitations.Add(new Invitation { TokenHash = Mottainai.Web.Domain.Invitations.InvitationToken.Generate().Hash, Role = MemberRole.Member, CreatedByUserId = owner.Id, CreatedAt = DateTimeOffset.UtcNow, ExpiresAt = DateTimeOffset.UtcNow.AddHours(72) });
        await tenantDb.SaveChangesAsync();

        tenantDb.SyncRunAccounts.Add(new SyncRunAccount { SyncRunId = syncRun.Id, BankAccountId = personal.Id, Status = SyncRunStatus.Succeeded, StartedAt = DateTimeOffset.UtcNow, Strategy = "longest" });
        tenantDb.BankConnectionAccounts.AddRange(
            new BankConnectionAccount { BankConnectionId = connection.Id, BankAccountId = personal.Id, EbAccountUid = $"uid-personal-{name}" },
            new BankConnectionAccount { BankConnectionId = connection.Id, BankAccountId = joint.Id, EbAccountUid = $"uid-joint-{name}" });
        tenantDb.BankAuthorisations.Add(new BankAuthorisation
        {
            UserId = owner.Id,
            EbApplicationId = application.Id,
            AspspName = "Mock ASPSP",
            AspspCountry = "ES",
            PsuType = "personal",
            ValidUntil = DateTimeOffset.UtcNow.AddDays(179),
            StateHash = System.Security.Cryptography.SHA256.HashData(Guid.NewGuid().ToByteArray()),
            CreatedAt = DateTimeOffset.UtcNow,
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(15),
        });
        await tenantDb.SaveChangesAsync();

        return new Family(tenant.Id, owner.Id, member.Id, application.Id, connection.Id, personal.Id, joint.Id, child.Id, transaction.Id, syncRun.Id);
    }

    public static ApplicationUser NewUser(string name) => new() { UserName = name, NormalizedUserName = name.ToUpperInvariant() };

    public static BankAccount NewAccount(Guid connectionId, string identificationHash, string? iban = null, IbanHash? ibanHash = null) =>
        new()
        {
            BankConnectionId = connectionId,
            EbIdentificationHash = identificationHash,
            IbanMasked = iban is null ? null : MaskedIban.From(iban),
            IbanHash = ibanHash,
            CashAccountType = "CACC",
            Currency = Eur,
        };

    public static Transaction NewTransaction(Guid accountId, string? entryReference, decimal amount, DateOnly date, string description = "Cafe Central", short occurrence = 0, TransactionStatus status = TransactionStatus.Booked) =>
        new()
        {
            BankAccountId = accountId,
            Source = TransactionSource.EnableBanking,
            EntryReference = entryReference,
            ContentHash = ContentHash.Compute(date, amount, "EUR", description, null, null, null),
            Occurrence = occurrence,
            Status = status,
            BookingDate = date,
            Amount = new Money(amount, Eur),
            Description = description,
            Raw = RawPayloadSanitizer.Sanitise("""{"entry_reference":"x"}"""),
            MovementType = amount < 0 ? MovementType.Expense : MovementType.Income,
        };
}

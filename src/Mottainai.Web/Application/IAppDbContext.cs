using Microsoft.EntityFrameworkCore;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Application;

/// <summary>The data the use cases read and write. Implemented by the EF Core context in Infrastructure.</summary>
public interface IAppDbContext
{
    DbSet<Tenant> Tenants { get; }

    DbSet<TenantMember> TenantMembers { get; }

    DbSet<EbApplication> EbApplications { get; }

    DbSet<BankConnection> BankConnections { get; }

    DbSet<BankAccount> BankAccounts { get; }

    DbSet<BankAccountHolder> BankAccountHolders { get; }

    DbSet<Balance> Balances { get; }

    DbSet<Transaction> Transactions { get; }

    DbSet<Category> Categories { get; }

    DbSet<ClassificationRule> ClassificationRules { get; }

    DbSet<ClassificationRuleVersion> ClassificationRuleVersions { get; }

    DbSet<Tag> Tags { get; }

    DbSet<TransactionTag> TransactionTags { get; }

    DbSet<ChangeSet> ChangeSets { get; }

    DbSet<ChangeSetItem> ChangeSetItems { get; }

    DbSet<MccRange> MccMap { get; }

    DbSet<SyncRun> SyncRuns { get; }

    DbSet<AuditEntry> AuditLog { get; }

    DbSet<Invitation> Invitations { get; }

    DbSet<BankConnectionAccount> BankConnectionAccounts { get; }

    DbSet<BankAuthorisation> BankAuthorisations { get; }

    DbSet<SyncRunAccount> SyncRunAccounts { get; }

    /// <summary>Global (not tenant-scoped): one row per scheduled window, counts only.</summary>
    DbSet<SyncWindow> SyncWindows { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

using System.Reflection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using OpenIddict.EntityFrameworkCore.Models;
using Mottainai.Web.Application;
using Mottainai.Web.Application.Tenancy;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Enums;
using Mottainai.Web.Domain.Market;
using Mottainai.Web.Domain.ValueObjects;
using Mottainai.Web.Infrastructure.Identity;
using Mottainai.Web.Infrastructure.OAuth;
using Mottainai.Web.Infrastructure.Persistence.Converters;

namespace Mottainai.Web.Infrastructure.Persistence;

/// <summary>
/// The only DbContext. It derives from IdentityDbContext so tenant_members can reference users (Identity tables are created now; sign-in
/// is S4). Tenant isolation, in layers (docs/decisions/0002-tenancy-model.md): tenant_id on every business table, global query filters,
/// the SaveChanges guard below, composite foreign keys, and an explicit system scope.
/// </summary>
public sealed class MottainaiDbContext(DbContextOptions<MottainaiDbContext> options, ITenantContext tenantContext, TimeProvider clock)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options), IAppDbContext, IDataProtectionKeyContext
{
    private static readonly MethodInfo TenantFilterMethod =
        typeof(MottainaiDbContext).GetMethod(nameof(ApplyTenantFilter), BindingFlags.Instance | BindingFlags.NonPublic)!;

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<TenantMember> TenantMembers => Set<TenantMember>();

    public DbSet<EbApplication> EbApplications => Set<EbApplication>();

    public DbSet<BankConnection> BankConnections => Set<BankConnection>();

    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();

    public DbSet<BankAccountHolder> BankAccountHolders => Set<BankAccountHolder>();

    public DbSet<Balance> Balances => Set<Balance>();

    public DbSet<Transaction> Transactions => Set<Transaction>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<ClassificationRule> ClassificationRules => Set<ClassificationRule>();

    public DbSet<ClassificationRuleVersion> ClassificationRuleVersions => Set<ClassificationRuleVersion>();

    public DbSet<Tag> Tags => Set<Tag>();

    public DbSet<TransactionTag> TransactionTags => Set<TransactionTag>();

    public DbSet<ChangeSet> ChangeSets => Set<ChangeSet>();

    public DbSet<InstrumentAnalysis> InstrumentAnalyses => Set<InstrumentAnalysis>();

    public DbSet<ChangeSetItem> ChangeSetItems => Set<ChangeSetItem>();

    public DbSet<MccRange> MccMap => Set<MccRange>();

    public DbSet<SyncRun> SyncRuns => Set<SyncRun>();

    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();

    public DbSet<Invitation> Invitations => Set<Invitation>();

    public DbSet<BankConnectionAccount> BankConnectionAccounts => Set<BankConnectionAccount>();

    public DbSet<BankAuthorisation> BankAuthorisations => Set<BankAuthorisation>();

    public DbSet<SyncRunAccount> SyncRunAccounts => Set<SyncRunAccount>();

    public DbSet<SyncWindow> SyncWindows => Set<SyncWindow>();

    public DbSet<DashboardCard> DashboardCards => Set<DashboardCard>();

    public DbSet<DashboardCardRow> DashboardCardRows => Set<DashboardCardRow>();

    // Global tables of S4 (read before a tenant is known; ADR 0005): sessions, platform admins and the Data Protection key ring.
    public DbSet<AuthSession> AuthSessions => Set<AuthSession>();

    public DbSet<PlatformAdmin> PlatformAdmins => Set<PlatformAdmin>();

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    // Global tables of S9 (ADR 0014/0015): the OpenIddict stores (applications, authorizations, scopes, tokens) and the single-use consent tickets.
    public DbSet<OAuthConsentTicket> OAuthConsentTickets => Set<OAuthConsentTicket>();

    // Global tables of INV-1 (market data, ADR 0017): reference data written by the app's own jobs, never tenant data.
    public DbSet<MarketInstrument> MarketInstruments => Set<MarketInstrument>();

    public DbSet<BrokerCatalogEntry> BrokerCatalog => Set<BrokerCatalogEntry>();

    public DbSet<InstrumentSymbol> InstrumentSymbols => Set<InstrumentSymbol>();

    public DbSet<MarketQuote> MarketQuotes => Set<MarketQuote>();

    public DbSet<MarketDailyBar> MarketDailyBars => Set<MarketDailyBar>();

    public DbSet<MarketDividend> MarketDividends => Set<MarketDividend>();

    public DbSet<MarketDividendStats> MarketDividendStats => Set<MarketDividendStats>();

    public DbSet<MarketIntradayCache> MarketIntradayCache => Set<MarketIntradayCache>();

    public DbSet<MarketCompanyProfile> CompanyProfiles => Set<MarketCompanyProfile>();

    public DbSet<MarketFundamentalYear> FundamentalYears => Set<MarketFundamentalYear>();

    public DbSet<MarketFundamentalSnapshot> FundamentalSnapshots => Set<MarketFundamentalSnapshot>();

    public DbSet<InstrumentClassification> InstrumentClassifications => Set<InstrumentClassification>();

    public DbSet<MarketAssetDescription> AssetDescriptions => Set<MarketAssetDescription>();

    public DbSet<FxRate> FxRates => Set<FxRate>();

    public DbSet<IndexMembership> IndexMemberships => Set<IndexMembership>();

    public DbSet<InstrumentRiskMetrics> InstrumentRiskMetrics => Set<InstrumentRiskMetrics>();

    public DbSet<MarketRefreshRun> MarketRefreshRuns => Set<MarketRefreshRun>();

    public DbSet<MarketFunnelRun> FunnelRuns => Set<MarketFunnelRun>();

    public DbSet<MarketFunnelEvaluation> FunnelEvaluations => Set<MarketFunnelEvaluation>();

    public DbSet<MarketFunnelMetrics> FunnelMetrics => Set<MarketFunnelMetrics>();

    public DbSet<MarketFocusChange> FocusChanges => Set<MarketFocusChange>();

    // INV-7: the warning checks (global, ADR 0017).
    public DbSet<MarketCheckRun> CheckRuns => Set<MarketCheckRun>();

    public DbSet<MarketInstrumentCheck> InstrumentChecks => Set<MarketInstrumentCheck>();

    public DbSet<MarketInstrumentScreen> InstrumentScreens => Set<MarketInstrumentScreen>();

    public DbSet<MarketCheckChange> CheckChanges => Set<MarketCheckChange>();

    public DbSet<MarketCheckReferenceRate> CheckReferenceRates => Set<MarketCheckReferenceRate>();

    public DbSet<MarketSourceHealthRecord> MarketSourceHealth => Set<MarketSourceHealthRecord>();

    // INV-5: official companies and their filings (global, ADR 0017).
    public DbSet<OfficialCompany> OfficialCompanies => Set<OfficialCompany>();

    public DbSet<OfficialSourceState> OfficialSourceStates => Set<OfficialSourceState>();

    public DbSet<OfficialReport> OfficialReports => Set<OfficialReport>();

    public DbSet<OfficialFiling> OfficialFilings => Set<OfficialFiling>();

    public DbSet<FilingSection> FilingSections => Set<FilingSection>();

    // Read by the query filters. They must be members of the context instance, never a captured service: EF caches the model once per
    // context type and re-evaluates these members on the current instance for every query.
    private bool IsSystemScope => tenantContext.IsSystem;

    private Guid FilterTenantId =>
        tenantContext.IsSystem ? Guid.Empty : tenantContext.TenantId ?? throw new TenantContextMissingException();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder.Properties<Currency>().HaveConversion<CurrencyConverter>();
        configurationBuilder.Properties<MaskedIban>().HaveConversion<MaskedIbanConverter>();
        configurationBuilder.Properties<IbanHash>().HaveConversion<IbanHashConverter>();

        configurationBuilder.Properties<MemberRole>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<EbApplicationStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<ConnectionStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TransactionSource>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TransactionStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<MovementType>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<ClassificationSource>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<CategoryKind>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<CategoryNature>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<ChangeSetStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<ChangeOrigin>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<ChangeSetKind>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TagSource>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<ItemOutcome>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<SyncTrigger>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<SyncRunStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<AccountKind>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<CardRowSign>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<AssetClass>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<ClassOrigin>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<EtpKind>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<SymbolOrigin>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<HomeRegion>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<ClassificationOrigin>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<HomeMicOrigin>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<IssuerOrigin>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<OfficialLinkOrigin>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<DistributionKind>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<ReturnBasis>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<MarketRunKind>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<MarketRunTrigger>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<MarketRunStatus>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(MottainaiDbContext).Assembly);

        // Category and tag paths are ltree. dbinit creates the extension (the migration owner cannot); this keeps the model honest.
        builder.HasPostgresExtension("ltree");

        // Layer 1 and 2: every tenant-scoped entity gets a tenant foreign key and the global filter.
        foreach (var type in builder.Model.GetEntityTypes().Select(t => t.ClrType).Where(t => typeof(ITenantScoped).IsAssignableFrom(t)).ToList())
        {
            builder.Entity(type).HasOne(typeof(Tenant)).WithMany().HasForeignKey(nameof(ITenantScoped.TenantId)).HasPrincipalKey(nameof(Tenant.Id));
            TenantFilterMethod.MakeGenericMethod(type).Invoke(this, [builder]);
        }

        builder.Entity<DataProtectionKey>().ToTable("data_protection_keys");

        // OpenIddict (S9) in the model, not in the options: the test and design-time contexts build their options by hand and must not diverge.
        builder.UseOpenIddict<Guid>();
        builder.Entity<OpenIddictEntityFrameworkCoreApplication<Guid>>().ToTable("oauth_applications");
        builder.Entity<OpenIddictEntityFrameworkCoreAuthorization<Guid>>().ToTable("oauth_authorizations");
        builder.Entity<OpenIddictEntityFrameworkCoreScope<Guid>>().ToTable("oauth_scopes");
        builder.Entity<OpenIddictEntityFrameworkCoreToken<Guid>>().ToTable("oauth_tokens");

        // Sign-in is only through Google and Microsoft: there is no password, and the database refuses one.
        builder.Entity<ApplicationUser>().ToTable(table => table.HasCheckConstraint("ck_users_no_password", "password_hash IS NULL"));

        // The tenant row is filtered by its own id.
        builder.Entity<Tenant>().HasQueryFilter(t => IsSystemScope || t.Id == FilterTenantId);

        // Nothing cascades: removing data is always an explicit decision.
        foreach (var foreignKey in builder.Model.GetEntityTypes().Where(t => t.ClrType.Namespace?.StartsWith("Mottainai.Web.Domain", StringComparison.Ordinal) == true).SelectMany(t => t.GetForeignKeys()))
        {
            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default) => Database.BeginTransactionAsync(cancellationToken);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        GuardAndStamp();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        GuardAndStamp();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ApplyTenantFilter<TEntity>(ModelBuilder builder)
        where TEntity : class, ITenantScoped =>
        builder.Entity<TEntity>().HasQueryFilter(e => IsSystemScope || e.TenantId == FilterTenantId);

    /// <summary>
    /// Layer 3: a tenant scope may only create, change or delete rows of its own tenant; a system scope may write anywhere but must name the
    /// tenant. Also stamps created and updated instants. (<c>ExecuteUpdate</c>, <c>ExecuteDelete</c> and raw SQL bypass this guard: see the ADR.)
    /// </summary>
    private void GuardAndStamp()
    {
        ChangeTracker.DetectChanges();
        var now = clock.GetUtcNow();

        foreach (var entry in ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToList())
        {
            if (entry.Entity is ITenantScoped scoped)
            {
                GuardTenantScoped(entry, scoped);
            }
            else if (entry.Entity is Tenant tenant)
            {
                GuardTenant(entry, tenant);
            }

            if (entry.Entity is ITimestamped stamped)
            {
                if (entry.State == EntityState.Added)
                {
                    stamped.CreatedAt = now;
                    stamped.UpdatedAt = now;
                }
                else if (entry.State == EntityState.Modified)
                {
                    stamped.UpdatedAt = now;
                }
            }
            else if (entry.Entity is Tenant created && entry.State == EntityState.Added)
            {
                created.CreatedAt = now;
            }
        }
    }

    private void GuardTenantScoped(EntityEntry entry, ITenantScoped scoped)
    {
        var type = entry.Metadata.ClrType.Name;

        if (tenantContext.IsSystem)
        {
            if (scoped.TenantId == Guid.Empty)
            {
                throw new TenantViolationException($"A {type} written in the system scope must name its tenant.");
            }

            return;
        }

        var tenantId = tenantContext.TenantId ?? throw new TenantContextMissingException();
        if (entry.State == EntityState.Added && scoped.TenantId == Guid.Empty)
        {
            scoped.TenantId = tenantId;
        }

        if (scoped.TenantId != tenantId
            || (entry.State == EntityState.Modified && entry.OriginalValues.GetValue<Guid>(nameof(ITenantScoped.TenantId)) != tenantId))
        {
            throw new TenantViolationException($"A {type} of another tenant cannot be written.");
        }
    }

    private void GuardTenant(EntityEntry entry, Tenant tenant)
    {
        if (tenantContext.IsSystem)
        {
            return;
        }

        var tenantId = tenantContext.TenantId ?? throw new TenantContextMissingException();
        if (tenant.Id != tenantId)
        {
            throw new TenantViolationException($"A {nameof(Tenant)} other than the current one cannot be written (state {entry.State}).");
        }
    }
}

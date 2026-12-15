using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using Mottainai.Web.Domain.Entities;
using Mottainai.Web.Domain.Market;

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

    /// <summary>INV-2: a family's saved analyses of market instruments (tenant data that points at global data).</summary>
    DbSet<InstrumentAnalysis> InstrumentAnalyses { get; }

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

    DbSet<DashboardCard> DashboardCards { get; }

    DbSet<DashboardCardRow> DashboardCardRows { get; }

    // INV-1: global market data (ADR 0017).
    DbSet<MarketInstrument> MarketInstruments { get; }

    DbSet<BrokerCatalogEntry> BrokerCatalog { get; }

    DbSet<InstrumentSymbol> InstrumentSymbols { get; }

    DbSet<MarketQuote> MarketQuotes { get; }

    DbSet<MarketDailyBar> MarketDailyBars { get; }

    DbSet<MarketDividend> MarketDividends { get; }

    DbSet<MarketDividendStats> MarketDividendStats { get; }

    DbSet<MarketIntradayCache> MarketIntradayCache { get; }

    DbSet<MarketCompanyProfile> CompanyProfiles { get; }

    DbSet<MarketFundamentalYear> FundamentalYears { get; }

    DbSet<MarketFundamentalSnapshot> FundamentalSnapshots { get; }

    DbSet<InstrumentClassification> InstrumentClassifications { get; }

    DbSet<MarketAssetDescription> AssetDescriptions { get; }

    DbSet<FxRate> FxRates { get; }

    DbSet<IndexMembership> IndexMemberships { get; }

    DbSet<InstrumentRiskMetrics> InstrumentRiskMetrics { get; }

    DbSet<MarketRefreshRun> MarketRefreshRuns { get; }

    DbSet<MarketFunnelRun> FunnelRuns { get; }

    DbSet<MarketFunnelEvaluation> FunnelEvaluations { get; }

    DbSet<MarketFunnelMetrics> FunnelMetrics { get; }

    DbSet<MarketFocusChange> FocusChanges { get; }

    DbSet<MarketCheckRun> CheckRuns { get; }

    DbSet<MarketInstrumentCheck> InstrumentChecks { get; }

    DbSet<MarketInstrumentScreen> InstrumentScreens { get; }

    DbSet<MarketCheckChange> CheckChanges { get; }

    DbSet<MarketCheckReferenceRate> CheckReferenceRates { get; }

    DbSet<MarketSourceHealthRecord> MarketSourceHealth { get; }

    DbSet<OfficialCompany> OfficialCompanies { get; }

    DbSet<OfficialSourceState> OfficialSourceStates { get; }

    DbSet<OfficialReport> OfficialReports { get; }

    DbSet<OfficialFiling> OfficialFilings { get; }

    DbSet<FilingSection> FilingSections { get; }

    /// <summary>The tracker of the context; bulk work clears it between chunks so a 50,000-row change set never holds them all.</summary>
    ChangeTracker ChangeTracker { get; }

    /// <summary>A database transaction around several saves, for a change that must be all or nothing (applying or undoing a change set).</summary>
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

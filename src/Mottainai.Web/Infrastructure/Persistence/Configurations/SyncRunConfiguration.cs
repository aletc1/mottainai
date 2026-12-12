using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Entities;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class SyncRunConfiguration : IEntityTypeConfiguration<SyncRun>
{
    public void Configure(EntityTypeBuilder<SyncRun> builder)
    {
        builder.ToTable("sync_runs");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.HasAlternateKey(r => new { r.TenantId, r.Id });
        builder.Property(r => r.ErrorCode).HasMaxLength(100);
        builder.HasIndex(r => new { r.TenantId, r.BankConnectionId, r.StartedAt });
        // The worker looks for runs that are waiting or whose lease expired.
        builder.HasIndex(r => new { r.Status, r.LeaseUntil });

        // One executing run per connection, and one run per connection per scheduled window (docs/decisions/0009-sync-concurrency-control.md).
        builder.HasIndex(r => r.BankConnectionId).IsUnique().HasFilter("status = 'Running'").HasDatabaseName("ux_sync_runs_running");
        builder.HasIndex(r => new { r.BankConnectionId, r.ScheduledFor }).IsUnique().HasFilter("scheduled_for IS NOT NULL").HasDatabaseName("ux_sync_runs_window");
        builder.HasIndex(r => r.WindowId);
        builder.HasOne<SyncWindow>().WithMany().HasForeignKey(r => r.WindowId).IsRequired(false);

        // Two workers on two replicas race for a run: the loser's update fails on the row version and it skips the run.
        builder.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();

        builder.HasOne<BankConnection>().WithMany().HasForeignKey(r => new { r.TenantId, r.BankConnectionId }).HasPrincipalKey(c => new { c.TenantId, c.Id });
    }
}

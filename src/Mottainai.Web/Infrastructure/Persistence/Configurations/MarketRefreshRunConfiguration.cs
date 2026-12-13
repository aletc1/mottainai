using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketRefreshRunConfiguration : IEntityTypeConfiguration<MarketRefreshRun>
{
    public void Configure(EntityTypeBuilder<MarketRefreshRun> builder)
    {
        builder.ToTable("market_refresh_runs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Scope).HasMaxLength(20);
        builder.Property(x => x.ErrorCode).HasMaxLength(100);
        builder.HasIndex(r => new { r.Kind, r.Scope, r.WindowAt }).IsUnique().HasFilter("window_at IS NOT NULL").HasDatabaseName("ux_market_runs_window");
        builder.HasIndex(r => new { r.Kind, r.Scope }).IsUnique().HasFilter("status = 'Running'").HasDatabaseName("ux_market_runs_running");
        builder.HasIndex(r => new { r.Status, r.LeaseUntil });
        // Two replicas race for a run: the loser's update fails on the row version and it skips the run.
        builder.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
    }
}

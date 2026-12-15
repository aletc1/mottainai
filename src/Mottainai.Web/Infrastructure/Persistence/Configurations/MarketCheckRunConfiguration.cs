using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketCheckRunConfiguration : IEntityTypeConfiguration<MarketCheckRun>
{
    public void Configure(EntityTypeBuilder<MarketCheckRun> builder)
    {
        builder.ToTable("check_runs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.ParamsHash).HasMaxLength(16);
        builder.Property(x => x.Params).HasColumnType("jsonb");
        builder.Property(x => x.Counts).HasColumnType("jsonb");
        builder.Property(x => x.ReferenceRate).HasPrecision(10, 6);
        builder.Property(x => x.ReferenceLabel).HasMaxLength(120);
        builder.HasIndex(x => x.RefreshRunId).IsUnique().HasDatabaseName("ux_check_runs_refresh_run");
        builder.HasIndex(x => x.AsOf);
        builder.HasOne<MarketFunnelRun>().WithMany().HasForeignKey(x => x.FunnelRunId);
    }
}

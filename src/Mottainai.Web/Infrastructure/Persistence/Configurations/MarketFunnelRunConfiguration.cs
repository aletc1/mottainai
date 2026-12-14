using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketFunnelRunConfiguration : IEntityTypeConfiguration<MarketFunnelRun>
{
    public void Configure(EntityTypeBuilder<MarketFunnelRun> builder)
    {
        builder.ToTable("funnel_runs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.ParamsHash).HasMaxLength(16);
        builder.Property(x => x.Params).HasColumnType("jsonb");
        builder.Property(x => x.FundamentalsAsOf).HasColumnType("jsonb");
        builder.Property(x => x.PricesAsOf).HasColumnType("jsonb");
        builder.Property(x => x.Counts).HasColumnType("jsonb");
        builder.HasIndex(x => x.RefreshRunId).IsUnique().HasDatabaseName("ux_funnel_runs_refresh_run");
        builder.HasIndex(x => x.AsOf);
        builder.HasOne<MarketFunnelRun>().WithMany().HasForeignKey(x => x.PreviousRunId);
    }
}

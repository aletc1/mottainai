using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketFunnelMetricsConfiguration : IEntityTypeConfiguration<MarketFunnelMetrics>
{
    public void Configure(EntityTypeBuilder<MarketFunnelMetrics> builder)
    {
        builder.ToTable("funnel_metrics");
        builder.HasKey(x => new { x.RunId, x.InstrumentId });
        builder.Property(x => x.Metrics).HasColumnType("jsonb");
        builder.HasOne<MarketFunnelEvaluation>().WithOne().HasForeignKey<MarketFunnelMetrics>(x => new { x.RunId, x.InstrumentId });
    }
}

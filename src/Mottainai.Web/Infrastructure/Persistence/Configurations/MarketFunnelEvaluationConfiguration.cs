using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketFunnelEvaluationConfiguration : IEntityTypeConfiguration<MarketFunnelEvaluation>
{
    public void Configure(EntityTypeBuilder<MarketFunnelEvaluation> builder)
    {
        builder.ToTable("funnel_evaluations");
        builder.HasKey(x => new { x.RunId, x.InstrumentId });
        builder.Property(x => x.Country).HasMaxLength(2);
        builder.Property(x => x.SectorKey).HasMaxLength(30);
        builder.Property(x => x.IndustryKey).HasMaxLength(40);
        builder.Property(x => x.Reason).HasMaxLength(10);
        builder.Property(x => x.FailedRule).HasMaxLength(40);
        builder.Property(x => x.FailedValue).HasMaxLength(60);
        builder.Property(x => x.PeerLevel).HasMaxLength(10);
        foreach (var ratio in new[] { nameof(MarketFunnelEvaluation.Quality), nameof(MarketFunnelEvaluation.FcfYield), nameof(MarketFunnelEvaluation.EvEbitda), nameof(MarketFunnelEvaluation.NetDebtEbitda), nameof(MarketFunnelEvaluation.ShareGrowth), nameof(MarketFunnelEvaluation.Pe), nameof(MarketFunnelEvaluation.FcfCv) })
        {
            builder.Property(ratio).HasPrecision(28, 8);
        }

        foreach (var percentile in new[] { nameof(MarketFunnelEvaluation.QualityPct), nameof(MarketFunnelEvaluation.FcfYieldPct), nameof(MarketFunnelEvaluation.EvEbitdaPct), nameof(MarketFunnelEvaluation.PricePct), nameof(MarketFunnelEvaluation.Score) })
        {
            builder.Property(percentile).HasPrecision(12, 6);
        }

        builder.Property(x => x.Valuation).HasColumnType("jsonb");
        builder.HasOne<MarketFunnelRun>().WithMany().HasForeignKey(x => x.RunId);
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);

        // Each view of the focus is a query on one of these.
        builder.HasIndex(x => new { x.RunId, x.GlobalRank });
        builder.HasIndex(x => new { x.RunId, x.Region, x.GlobalRank });
        builder.HasIndex(x => new { x.RunId, x.SectorKey, x.GlobalRank });
        builder.HasIndex(x => new { x.RunId, x.IndustryKey, x.GlobalRank });
        builder.HasIndex(x => new { x.InstrumentId, x.RunId });
    }
}

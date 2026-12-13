using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class InstrumentRiskMetricsConfiguration : IEntityTypeConfiguration<InstrumentRiskMetrics>
{
    public void Configure(EntityTypeBuilder<InstrumentRiskMetrics> builder)
    {
        builder.ToTable("instrument_risk_metrics");
        builder.HasKey(x => new { x.InstrumentId, x.Basis });
        builder.Property(x => x.Currency).HasMaxLength(3);
        builder.Property(x => x.YearsOfHistory).HasPrecision(12,6);
        builder.Property(x => x.AnnualisedReturn10Y).HasPrecision(12,6);
        builder.Property(x => x.AnnualisedReturn5Y).HasPrecision(12,6);
        builder.Property(x => x.Volatility).HasPrecision(12,6);
        builder.Property(x => x.MaxDrawdown).HasPrecision(12,6);
        builder.Property(x => x.BestYearReturn).HasPrecision(12,6);
        builder.Property(x => x.WorstYearReturn).HasPrecision(12,6);
        builder.Property(x => x.TotalReturn).HasPrecision(12,6);
        builder.Property(x => x.Worst12Months).HasPrecision(12,6);
        builder.Property(x => x.ReturnRiskRatio).HasPrecision(12,6);
        builder.Property(x => x.PositiveMonthsPct).HasPrecision(12,6);
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
    }
}

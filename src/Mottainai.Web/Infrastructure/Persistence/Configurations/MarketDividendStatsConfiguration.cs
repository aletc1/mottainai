using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketDividendStatsConfiguration : IEntityTypeConfiguration<MarketDividendStats>
{
    public void Configure(EntityTypeBuilder<MarketDividendStats> builder)
    {
        builder.ToTable("market_dividend_stats");
        builder.HasKey(x => x.InstrumentId);
        builder.Property(x => x.AnnualRate).HasPrecision(20,8);
        builder.Property(x => x.PayoutRatio).HasPrecision(12,6);
        builder.Property(x => x.Source).HasMaxLength(20);
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
    }
}

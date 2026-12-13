using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketIntradayCacheConfiguration : IEntityTypeConfiguration<MarketIntradayCache>
{
    public void Configure(EntityTypeBuilder<MarketIntradayCache> builder)
    {
        builder.ToTable("market_intraday_cache");
        builder.HasKey(x => new { x.InstrumentId, x.SessionDate });
        builder.Property(x => x.Bars).HasColumnType("jsonb");
        builder.Property(x => x.Source).HasMaxLength(20);
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
    }
}

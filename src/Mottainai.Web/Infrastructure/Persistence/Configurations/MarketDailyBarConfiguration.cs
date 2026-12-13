using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketDailyBarConfiguration : IEntityTypeConfiguration<MarketDailyBar>
{
    public void Configure(EntityTypeBuilder<MarketDailyBar> builder)
    {
        builder.ToTable("market_daily_bars");
        builder.HasKey(x => new { x.InstrumentId, x.BarDate });
        builder.Property(x => x.Open).HasPrecision(20,8);
        builder.Property(x => x.High).HasPrecision(20,8);
        builder.Property(x => x.Low).HasPrecision(20,8);
        builder.Property(x => x.Close).HasPrecision(20,8);
        builder.Property(x => x.AdjClose).HasPrecision(20,8);
        builder.Property(x => x.Currency).HasMaxLength(3);
        builder.Property(x => x.Source).HasMaxLength(20);
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
    }
}

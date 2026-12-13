using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketQuoteConfiguration : IEntityTypeConfiguration<MarketQuote>
{
    public void Configure(EntityTypeBuilder<MarketQuote> builder)
    {
        builder.ToTable("market_quotes");
        builder.HasKey(x => x.InstrumentId);
        builder.Property(x => x.Price).HasPrecision(20,8);
        builder.Property(x => x.Change).HasPrecision(20,8);
        builder.Property(x => x.ChangePercent).HasPrecision(12,6);
        builder.Property(x => x.DayLow).HasPrecision(20,8);
        builder.Property(x => x.DayHigh).HasPrecision(20,8);
        builder.Property(x => x.Low52Week).HasPrecision(20,8);
        builder.Property(x => x.High52Week).HasPrecision(20,8);
        builder.Property(x => x.PreviousClose).HasPrecision(20,8);
        builder.Property(x => x.Exchange).HasMaxLength(40);
        builder.Property(x => x.Currency).HasMaxLength(3);
        builder.Property(x => x.Source).HasMaxLength(20);
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketDividendConfiguration : IEntityTypeConfiguration<MarketDividend>
{
    public void Configure(EntityTypeBuilder<MarketDividend> builder)
    {
        builder.ToTable("market_dividends");
        builder.HasKey(x => new { x.InstrumentId, x.ExDate });
        builder.Property(x => x.Amount).HasPrecision(20,8);
        builder.Property(x => x.Currency).HasMaxLength(3);
        builder.Property(x => x.Source).HasMaxLength(20);
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
    }
}

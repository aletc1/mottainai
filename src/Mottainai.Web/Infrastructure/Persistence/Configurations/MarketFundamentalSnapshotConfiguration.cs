using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketFundamentalSnapshotConfiguration : IEntityTypeConfiguration<MarketFundamentalSnapshot>
{
    public void Configure(EntityTypeBuilder<MarketFundamentalSnapshot> builder)
    {
        builder.ToTable("market_fundamental_snapshots");
        builder.HasKey(x => new { x.InstrumentId, x.Source });
        builder.Property(x => x.Source).HasMaxLength(20);
        builder.Property(x => x.MarketCapCurrency).HasMaxLength(3);
        builder.Property(x => x.FinancialCurrency).HasMaxLength(3);
        builder.Property(x => x.SourceSector).HasMaxLength(100);
        builder.Property(x => x.SourceIndustry).HasMaxLength(100);
        builder.Property(x => x.LastErrorCode).HasMaxLength(40);
        builder.Property(x => x.MarketCap).HasPrecision(18, 2);
        builder.Property(x => x.MarketCapEur).HasPrecision(18, 2);
        builder.Property(x => x.Price).HasPrecision(20, 8);
        builder.Property(x => x.EnterpriseValue).HasPrecision(18, 2);
        builder.Property(x => x.TrailingPe).HasPrecision(18, 4);
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
        builder.HasIndex(x => new { x.Source, x.FetchedAt });
        builder.HasIndex(x => x.MarketCapEur);
    }
}

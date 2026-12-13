using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class BrokerCatalogEntryConfiguration : IEntityTypeConfiguration<BrokerCatalogEntry>
{
    public void Configure(EntityTypeBuilder<BrokerCatalogEntry> builder)
    {
        builder.ToTable("broker_catalog");
        builder.HasKey(x => new { x.Source, x.InstrumentId });
        builder.Property(x => x.Source).HasMaxLength(20);
        builder.Property(x => x.RawType).HasMaxLength(40);
        builder.Property(x => x.SectorText).HasMaxLength(100);
        builder.Property(x => x.Country).HasMaxLength(2);
        builder.Property(x => x.Issuer).HasMaxLength(100);
        builder.Property(x => x.Indices).HasColumnType("text[]");
        builder.Property(x => x.Derivatives).HasColumnType("text[]");
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
    }
}

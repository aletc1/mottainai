using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketAssetDescriptionConfiguration : IEntityTypeConfiguration<MarketAssetDescription>
{
    public void Configure(EntityTypeBuilder<MarketAssetDescription> builder)
    {
        builder.ToTable("asset_descriptions");
        builder.HasKey(x => new { x.InstrumentId, x.Language });
        builder.Property(x => x.Language).HasMaxLength(2);
        builder.Property(x => x.Title).HasMaxLength(200);
        builder.Property(x => x.Text).HasColumnType("text");
        builder.Property(x => x.SourceUrl).HasMaxLength(500);
        builder.Property(x => x.WikidataId).HasMaxLength(20);
        builder.Property(x => x.Licence).HasMaxLength(20);
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
    }
}

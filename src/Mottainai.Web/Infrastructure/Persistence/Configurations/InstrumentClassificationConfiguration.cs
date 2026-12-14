using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class InstrumentClassificationConfiguration : IEntityTypeConfiguration<InstrumentClassification>
{
    public void Configure(EntityTypeBuilder<InstrumentClassification> builder)
    {
        builder.ToTable("instrument_classifications");
        builder.HasKey(x => x.InstrumentId);
        builder.Property(x => x.SectorKey).HasMaxLength(30);
        builder.Property(x => x.IndustryKey).HasMaxLength(40);
        builder.Property(x => x.SourceLabel).HasMaxLength(220);
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
        builder.HasIndex(x => new { x.SectorKey, x.IndustryKey });
    }
}

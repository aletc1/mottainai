using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketCheckChangeConfiguration : IEntityTypeConfiguration<MarketCheckChange>
{
    public void Configure(EntityTypeBuilder<MarketCheckChange> builder)
    {
        builder.ToTable("instrument_check_changes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.CheckKey).HasMaxLength(30);
        builder.Property(x => x.FromLevel).HasMaxLength(14);
        builder.Property(x => x.ToLevel).HasMaxLength(14);
        builder.Property(x => x.Value).HasPrecision(20, 8);
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
        builder.HasIndex(x => new { x.InstrumentId, x.CheckKey, x.At });
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketInstrumentCheckConfiguration : IEntityTypeConfiguration<MarketInstrumentCheck>
{
    public void Configure(EntityTypeBuilder<MarketInstrumentCheck> builder)
    {
        builder.ToTable("instrument_checks");
        builder.HasKey(x => new { x.InstrumentId, x.CheckKey });
        builder.Property(x => x.CheckKey).HasMaxLength(30);
        builder.Property(x => x.Level).HasMaxLength(14);
        builder.Property(x => x.Reason).HasMaxLength(80);
        builder.Property(x => x.Detail).HasColumnType("jsonb");
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
        builder.HasIndex(x => new { x.CheckKey, x.Level });
    }
}

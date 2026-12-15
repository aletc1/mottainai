using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketInstrumentScreenConfiguration : IEntityTypeConfiguration<MarketInstrumentScreen>
{
    public void Configure(EntityTypeBuilder<MarketInstrumentScreen> builder)
    {
        builder.ToTable("instrument_screens");
        builder.HasKey(x => x.InstrumentId);
        builder.Property(x => x.InstrumentId).ValueGeneratedNever();
        builder.Property(x => x.Detail).HasColumnType("jsonb");
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
        // "Meets the initial screen" in the explorer: nothing not met and nothing without data.
        builder.HasIndex(x => new { x.NotMet, x.NoData });
    }
}

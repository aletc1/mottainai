using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class InstrumentSymbolConfiguration : IEntityTypeConfiguration<InstrumentSymbol>
{
    public void Configure(EntityTypeBuilder<InstrumentSymbol> builder)
    {
        builder.ToTable("instrument_symbols");
        builder.HasKey(x => new { x.InstrumentId, x.Provider });
        builder.Property(x => x.Provider).HasMaxLength(20);
        builder.Property(x => x.Symbol).HasMaxLength(40);
        builder.Property(x => x.ExchangeCode).HasMaxLength(10);
        builder.Property(x => x.Currency).HasMaxLength(3);
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
    }
}

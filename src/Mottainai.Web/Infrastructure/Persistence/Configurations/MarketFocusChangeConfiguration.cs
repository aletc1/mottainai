using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketFocusChangeConfiguration : IEntityTypeConfiguration<MarketFocusChange>
{
    public void Configure(EntityTypeBuilder<MarketFocusChange> builder)
    {
        builder.ToTable("focus_changes");
        builder.HasKey(x => new { x.RunId, x.Scope, x.InstrumentId });
        builder.Property(x => x.Scope).HasMaxLength(80);
        builder.Property(x => x.Change).HasMaxLength(10);
        builder.Property(x => x.Reason).HasMaxLength(10);
        builder.Property(x => x.ReasonDetail).HasMaxLength(60);
        builder.HasOne<MarketFunnelRun>().WithMany().HasForeignKey(x => x.RunId);
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
        builder.HasIndex(x => new { x.InstrumentId, x.Scope, x.RunId });
    }
}

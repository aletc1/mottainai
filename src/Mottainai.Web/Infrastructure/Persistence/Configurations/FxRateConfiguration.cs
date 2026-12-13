using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class FxRateConfiguration : IEntityTypeConfiguration<FxRate>
{
    public void Configure(EntityTypeBuilder<FxRate> builder)
    {
        builder.ToTable("fx_rates");
        builder.HasKey(x => new { x.RateDate, x.Currency });
        builder.Property(x => x.Currency).HasMaxLength(3);
        builder.Property(x => x.EurRate).HasPrecision(18,8);
        builder.Property(x => x.Source).HasMaxLength(20);
    }
}

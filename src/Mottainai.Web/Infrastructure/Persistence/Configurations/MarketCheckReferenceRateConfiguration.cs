using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketCheckReferenceRateConfiguration : IEntityTypeConfiguration<MarketCheckReferenceRate>
{
    public void Configure(EntityTypeBuilder<MarketCheckReferenceRate> builder)
    {
        builder.ToTable("check_reference_rates");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Rate).HasPrecision(10, 6);
        builder.Property(x => x.Label).HasMaxLength(120);
        builder.HasIndex(x => x.SetAt);
    }
}

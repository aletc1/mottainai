using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Mottainai.Web.Domain.Market;

namespace Mottainai.Web.Infrastructure.Persistence.Configurations;

public sealed class MarketCompanyProfileConfiguration : IEntityTypeConfiguration<MarketCompanyProfile>
{
    public void Configure(EntityTypeBuilder<MarketCompanyProfile> builder)
    {
        builder.ToTable("company_profiles");
        builder.HasKey(x => new { x.InstrumentId, x.Source });
        builder.Property(x => x.Source).HasMaxLength(20);
        builder.Property(x => x.Sector).HasMaxLength(100);
        builder.Property(x => x.Industry).HasMaxLength(100);
        builder.Property(x => x.Country).HasMaxLength(60);
        builder.Property(x => x.LogoUrl).HasMaxLength(500);
        builder.Property(x => x.Website).HasMaxLength(300);
        builder.HasOne<MarketInstrument>().WithMany().HasForeignKey(x => x.InstrumentId);
    }
}
